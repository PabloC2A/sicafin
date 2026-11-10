using SICAFIN.Desktop.Services;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

public sealed class GuideProgressServiceTests : IDisposable
{
    private readonly string directory = Path.Combine(CarpetasPrueba.Raiz, "sicafin-guide-test-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Reload_RetainsLastStepVisitedAndCompletion_WithoutSharingUsers()
    {
        var user = Guid.NewGuid();
        var service = new GuideProgressService(user, directory);
        service.Visit("main", "Header|Institución");
        service.Visit("main", "Header|Reportes");
        service.Finish("main");
        var saved = new GuideProgressService(user, directory).Get("main")!;
        Assert.Equal("Header|Reportes", saved.LastStep);
        Assert.Equal(2, saved.Visited.Count);
        Assert.True(saved.Finished);
        Assert.Null(new GuideProgressService(Guid.NewGuid(), directory).Get("main"));
    }

    [Fact]
    public void Reset_OnlyClearsChosenGuide_AndPersists()
    {
        var user = Guid.NewGuid();
        var service = new GuideProgressService(user, directory);
        service.Visit("main", "first");
        service.Visit("products", "second");
        service.Reset("main");
        var restored = new GuideProgressService(user, directory);
        Assert.Null(restored.Get("main"));
        Assert.Equal("second", restored.Get("products")!.LastStep);
    }

    [Fact]
    public void CorruptFile_ReportsWarning_AndAllowsFreshProgress()
    {
        var user = Guid.NewGuid();
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, user.ToString("N") + ".json"), "{invalid");
        var service = new GuideProgressService(user, directory);
        Assert.NotNull(service.Warning);
        Assert.Null(service.Get("main"));
        service.Visit("main", "first");
        Assert.Null(service.Warning);
        Assert.Equal("first", new GuideProgressService(user, directory).Get("main")!.LastStep);
    }

    [Fact]
    public void WriteFailure_KeepsSessionProgress_AndReportsWarning()
    {
        Directory.CreateDirectory(directory);
        var blocked = Path.Combine(directory, "file-as-directory");
        File.WriteAllText(blocked, "test");
        var service = new GuideProgressService(Guid.NewGuid(), blocked);
        service.Visit("main", "first");
        Assert.NotNull(service.Warning);
        Assert.Equal("first", service.Get("main")!.LastStep);
    }

    public void Dispose()
    {
        if (!Directory.Exists(directory)) return;
        foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
        Directory.Delete(directory);
    }
}
