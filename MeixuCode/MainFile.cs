using System.Linq;
using System.Reflection;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;

namespace Meixu;

[ModInitializer(nameof(Initialize))]
public static partial class MainFile
{
    public const string ModId = "Meixu";
    public const string CompileFrameworkVersion = "0.6.22";
    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } =
        RitsuLibFramework.CreateLogger(ModId);

    public static void Initialize()
    {
        RegisterContent();
        var frameworkAssembly = typeof(RitsuLibFramework).Assembly;
        var frameworkVersion = frameworkAssembly.GetName().Version?.ToString(3) ?? "<missing>";
        var compat = frameworkAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "Sts2ApiCompat")?.Value ?? "<missing>";
        Logger.Info($"[T2MOD-SELFTEST] {ModId} loaded ok framework=RitsuLib frameworkVersion={frameworkVersion} compileFrameworkVersion={CompileFrameworkVersion} host=0.115.0 compat={compat}");
        if (CommandLineHelper.HasArg("t2selftest")) SelfTestKit.Arm();
    }

    static partial void RegisterContent();
}
