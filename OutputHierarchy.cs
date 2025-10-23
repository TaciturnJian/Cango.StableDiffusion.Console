using HPPH;
using HPPH.SkiaSharp;

namespace Cango.StableDiffusion.Console;

internal class OutputHierarchy
{
    public string OutputDirectory { get; set; } = "outputs";
    
    public static string HashPromptsToNumber16(string prompts)
    {
        return Math.Abs(prompts.GetHashCode()).ToString().PadLeft(16, '0');
    }

    public string NewImage(GenerateParameters parameters, DateTime begin, DateTime end, IImage<ColorRGB> image)
    {
        var params_text = parameters.ToCommands();
        var hash_text = HashPromptsToNumber16(params_text);
        var begin_date_text = begin.ToString("yyyy-MM-dd");
        var begin_clock_text = begin.ToString("hh-mm-ss");
        var elapsed_text = $"{(end - begin).TotalSeconds}s";
        var directory = $"{OutputDirectory}/{begin_date_text}+{hash_text}";
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var prompt_file = $"{directory}/prompts.txt";
        if (!File.Exists(prompt_file))
        {
            File.WriteAllText(prompt_file, params_text);
        }

        var image_file = $"{directory}/{begin_clock_text}+{elapsed_text}.png";
        File.WriteAllBytes(image_file, image.ToPng());
        return image_file;
    }
}