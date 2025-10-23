using System.Reflection;
using System.Text;
using StableDiffusion.NET;

namespace Cango.StableDiffusion.Console;

internal class InteractiveModel : IDisposable
{
    public bool IsDisposed { get; private set; }

    public bool IsRunning { get; private set; } = true;

    public void Exit(string message)
    {
        DisplayText($"正在停止，停止消息为：{message}");
        IsRunning = false;
    }

    [InteractiveParameter("正面提示词")] public string PositivePrompt { get; private set; } = "";

    [InteractiveParameter("负面提示词")] public string NegativePrompt { get; private set; } = "";

    [InteractiveParameter("Cfg值")] public float Cfg { get; private set; } = 7.5f;

    private readonly OutputHierarchy OHierarchy = new();

    [InteractiveParameter("输出路径")] public string OutputPath
    {
        get => OHierarchy.OutputDirectory;
        set => OHierarchy.OutputDirectory = value;
    }

    private bool IsCommandsInitialized;
    private readonly Dictionary<string, Action<string>> Commands = new();

    public string StableDiffusionModelPath { get; private set; } = "";

    public void DisplayStableDiffusionModelPath(string _)
    {
        DisplayText($"StableDiffusion模型的路径({StableDiffusionModelPath})");
    }

    public DiffusionModel? StableDiffusionModel { get; private set; }

    [InteractiveParameter("随机种子")] public int RandomSeed { get; private set; } = -1;

    [InteractiveParameter("图片宽度")] public int ImageWidth { get; private set; } = 512;

    [InteractiveParameter("图片高度")] public int ImageHeight { get; private set; } = 512;

    [InteractiveParameter("采样步数")] public int SampleSteps { get; private set; } = 18;

    public static void DisplayText(string text)
    {
        System.Console.WriteLine($"[InteractiveModel] {text}");
    }

    public void ConsoleLoop()
    {
        if (Backends.CudaBackend.IsAvailable)
        {
            DisplayText("正在激活 CUDA 后端");
            Backends.CudaBackend.IsEnabled = true;
            DisplayText($"CUDA版本：{Backends.CudaBackend.CudaVersion}");
        }

        //Backends.CpuBackend.IsEnabled = false;
        if (Backends.CpuBackend.IsAvailable)
        {
            DisplayText("正在激活 CPU 后端");
            Backends.CpuBackend.IsEnabled = true;
            DisplayText($"CPU AVX扩展：{Backends.CpuBackend.Avx}");
        }

        //Backends.VulkanBackend.IsEnabled = false;
        if (Backends.VulkanBackend.IsAvailable)
        {
            DisplayText("正在激活 Vulkan 后端");
            Backends.VulkanBackend.IsEnabled = true;
        }
        
        while (IsRunning)
        {
            System.Console.Write(">> ");
            InputText(System.Console.ReadLine() ?? "");
        }
    }

    public void DisplayCommands(string _)
    {
        var sb = new StringBuilder();
        sb.AppendLine("指令列表：");
        foreach (var key in Commands.Keys)
        {
            sb.AppendLine($"\t{key}");
        }

        DisplayText(sb.ToString());
    }

    private void InitializeCommands()
    {
        if (IsCommandsInitialized)
        {
            DisplayText("忽略重复初始化指令");
            return;
        }

        Commands.Add(nameof(DisplayText), DisplayText);
        Commands.Add(nameof(DisplayCommands), DisplayCommands);
        Commands.Add(nameof(Exit), Exit);
        Commands.Add(nameof(SetModel), SetModel);
        Commands.Add(nameof(DisplayStableDiffusionModelPath), DisplayStableDiffusionModelPath);
        Commands.Add(nameof(GenerateImage), GenerateImage);
        Commands.Add(nameof(ExecuteFile), ExecuteFile);
        Commands.Add(nameof(InputText), InputText);
        AutoRegisterInteractiveProperties();

        IsCommandsInitialized = true;
    }

    private void AutoRegisterInteractiveProperties()
    {
        var props = GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (var prop in props)
        {
            if (prop.GetCustomAttribute<InteractiveParameterAttribute>() is null) continue;

            // 必须可读并且有 setter（哪怕是私有的）
            var getter = prop.GetGetMethod(true);
            var setter = prop.GetSetMethod(true);
            if (getter == null || setter == null) continue;

            var prop_name = prop.Name;

            // 注册 Set<PropertyName>
            Commands[$"Set{prop_name}"] = args =>
            {
                if (!TryParseValue(args, prop.PropertyType, out var parsed))
                {
                    DisplayText($"从文本中解析 {prop_name} 值失败，输入文本：{args}");
                    return;
                }

                try
                {
                    // 使用 setter.Invoke 以支持私有 setter
                    setter.Invoke(this, [parsed]);
                    DisplayText($"{prop_name} 已设置为({parsed})");
                }
                catch (Exception ex)
                {
                    DisplayText($"设置 {prop_name} 时发生异常：{ex.Message}");
                }
            };

            // 注册 Display<PropertyName>
            Commands[$"Display{prop_name}"] = _ =>
            {
                try
                {
                    var value = getter.Invoke(this, []);
                    DisplayText($"{prop_name}({value})");
                }
                catch (Exception ex)
                {
                    DisplayText($"显示 {prop_name} 时发生异常：{ex.Message}");
                }
            };
        }
    }

    private static bool TryParseValue(string text, Type targetType, out object? value)
    {
        value = null;
        if (targetType == typeof(string))
        {
            value = text;
            return true;
        }

        if (targetType == typeof(int))
        {
            if (!int.TryParse(text, out var v)) return false;
            value = v;
            return true;
        }

        if (targetType == typeof(long))
        {
            if (!long.TryParse(text, out var v)) return false;
            value = v;
            return true;
        }

        if (targetType == typeof(float))
        {
            if (!float.TryParse(text, out var v)) return false;
            value = v;
            return true;
        }

        if (targetType == typeof(double))
        {
            if (!double.TryParse(text, out var v)) return false;
            value = v;
            return true;
        }

        if (targetType == typeof(bool))
        {
            if (bool.TryParse(text, out var v))
            {
                value = v;
                return true;
            }

            switch (text)
            {
                // 支持 0/1
                case "0":
                    value = false;
                    return true;
                case "1":
                    value = true;
                    return true;
                default:
                    return false;
            }
        }

        if (!targetType.IsEnum) return false;
        try
        {
            value = Enum.Parse(targetType, text, ignoreCase: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ExecuteCommand(string command, string args)
    {
        if (command.Length == 0)
        {
            DisplayText("用户指令为空");
            return;
        }

        if (!IsCommandsInitialized)
        {
            InitializeCommands();
        }

        if (!Commands.TryGetValue(command, out var action))
        {
            DisplayText($"未知指令：{command}");
            return;
        }

        action(args);
    }

    public void InputText(string text)
    {
        // 指令格式： command args
        if (text.Length == 0)
        {
            DisplayText("用户输入为空");
            return;
        }

        var first_space_index = text.IndexOf(' ');
        var command = first_space_index == -1 ? text : text[..first_space_index];
        var args = first_space_index == -1 ? "" : text[(first_space_index + 1)..];

        ExecuteCommand(command, args);
    }

    private void DisposeStableDiffusionModel()
    {
        if (StableDiffusionModel is null) return;
        StableDiffusionModel.Dispose();
        StableDiffusionModel = null;
        StableDiffusionModelPath = "";
    }


    public void SetModel(string path)
    {
        if (path.StartsWith('"') && path.EndsWith('"'))
        {
            path = path[1..^1];
        }

        if (!File.Exists(path))
        {
            DisplayText($"无法加载StableDiffusion模型，指定的路径不是文件：{path}");
            return;
        }

        if (path == StableDiffusionModelPath)
        {
            DisplayText($"跳过加载模型，当前已经是目标模型：{path}");
            return;
        }

        DisposeStableDiffusionModel();

        DisplayText($"正在加载模型：{path}");

        try
        {
            StableDiffusionModel = ModelBuilder
                .StableDiffusion(path)
                .WithMultithreading()
                .Build();
            StableDiffusionModelPath = path;
        }
        catch (Exception ex)
        {
            DisplayText($"在加载StableDiffusion模型时发生异常：{ex}");
            DisposeStableDiffusionModel();
        }
    }

    public GenerateParameters GetCurrentGenerateParameters()
    {
        return new GenerateParameters(
            StableDiffusionModelPath,
            PositivePrompt,
            NegativePrompt,
            Cfg,
            SampleSteps,
            ImageWidth,
            ImageHeight);
    }

    public void ExecuteFile(string filepath)
    {
        if (!File.Exists(filepath))
        {
            DisplayText($"要执行的文件不存在：{filepath}");
            return;
        }

        try
        {
            var buffer = "";
            foreach (var line in File.ReadAllLines(filepath))
            {
                if (line.StartsWith('#')) continue; // 注释行
                if (line.EndsWith('\\'))
                {
                    buffer = line[..^1];
                    continue;
                }
                
                if (buffer.Length > 0)
                {
                    InputText(buffer + line);
                    buffer = "";
                }
                else
                {
                    if (line.Length == 0) continue;
                    InputText(line);
                }
            }
        }
        catch (Exception ex)
        {
            DisplayText($"在执行文件时发生错误：{ex}");
        }
    }

    public void GenerateImage(string batch)
    {
        if (StableDiffusionModel is null)
        {
            DisplayText("无法生成图片：未加载StableDiffusion模型");
            return;
        }

        var diff_params = StableDiffusionModel.GetDefaultParameter();
        diff_params.CfgScale = Cfg;
        diff_params.Height = ImageHeight;
        diff_params.Width = ImageWidth;
        diff_params.NegativePrompt = NegativePrompt;
        diff_params.SampleSteps = SampleSteps;
        diff_params.Seed = RandomSeed == -1 ? DateTime.Now.GetHashCode() : RandomSeed;
        DisplayText($"本次生成随机种子：{diff_params.Seed}");

        try
        {
            
            var begin = DateTime.Now;
            var image = StableDiffusionModel.TextToImage(PositivePrompt, diff_params);
            var end = DateTime.Now;
            var file = OHierarchy.NewImage(GetCurrentGenerateParameters(), begin, end, image);
            DisplayText($"生成的图片已保存到路径：{file}");
        }
        catch (Exception ex)
        {
            DisplayText($"在生成图片时发生异常：{ex}");
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (IsDisposed) return;
        if (disposing)
        {
            DisposeStableDiffusionModel();
        }

        IsDisposed = true;
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}