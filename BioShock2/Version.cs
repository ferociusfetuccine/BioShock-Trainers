using System.Reflection;

[assembly: AssemblyVersion(TrainerVersion.Number + ".0")]
[assembly: AssemblyFileVersion(TrainerVersion.Number)]
[assembly: AssemblyInformationalVersion(TrainerVersion.Number)]

internal static class TrainerVersion {
    public const string Number = "1.0.5";
    public const string Label = "v" + Number;
}
