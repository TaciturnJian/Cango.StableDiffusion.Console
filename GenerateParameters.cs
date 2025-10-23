using System.Reflection;
using System.Text;

namespace Cango.StableDiffusion.Console;

internal record GenerateParameters(
    string StableDiffusionModelPath,
    string PositivePrompt,
    string NegativePrompt,
    float Cfg,
    int SampleSteps,
    int ImageWidth,
    int ImageHeight)
{
    public string ToCommands()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"SetModel {StableDiffusionModelPath}");
        sb.AppendLine($"SetPositivePrompt {PositivePrompt}");
        sb.AppendLine($"SetNegativePrompt {NegativePrompt}");
        sb.AppendLine($"SetCfg {Cfg}");
        sb.AppendLine($"SetSampleSteps {SampleSteps}");
        sb.AppendLine($"SetImageWidth {ImageWidth}");
        sb.AppendLine($"SetImageHeight {ImageHeight}");
        return sb.ToString();
    }
}