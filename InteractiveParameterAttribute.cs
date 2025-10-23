namespace Cango.StableDiffusion.Console;

[AttributeUsage(AttributeTargets.Property)]
internal sealed class InteractiveParameterAttribute(string displayName) : Attribute
{
    public readonly string DisplayName = displayName;
}