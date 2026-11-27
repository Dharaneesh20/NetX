using NETX.Contracts.Models;
using NETX.Storage;
using Xunit;

namespace NETX.UnitTests;

public class PresetRepositoryTests : IAsyncLifetime
{
    private string _dbPath = null!;
    private SqlitePresetRepository _repo = null!;

    public async Task InitializeAsync()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"netx_test_{Guid.NewGuid():N}.db");
        _repo = new SqlitePresetRepository(_dbPath);
        await _repo.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _repo.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Fact]
    public async Task Initialize_SeedsBuiltInPresets()
    {
        var presets = await _repo.GetAllAsync();
        Assert.Contains(presets, p => p.Name == "Gaming" && p.IsBuiltIn);
        Assert.Contains(presets, p => p.Name == "Work" && p.IsBuiltIn);
        Assert.Contains(presets, p => p.Name == "Entertainment" && p.IsBuiltIn);
    }

    [Fact]
    public async Task CreateAndRetrieveCustomPreset_PersistsRules()
    {
        var ifaceGuid = Guid.NewGuid();
        var preset = new Preset
        {
            Name = "Custom Test",
            Description = "Unit test preset",
            Rules =
            [
                new RoutingRule
                {
                    AppId = "win32:1234567890ABCDEF",
                    InterfaceGuid = ifaceGuid,
                    Action = RuleAction.Route
                }
            ]
        };

        var created = await _repo.CreateAsync(preset);
        Assert.True(created.Id > 0);

        var fetched = await _repo.GetByIdAsync(created.Id);
        Assert.NotNull(fetched);
        Assert.Equal("Custom Test", fetched.Name);
        Assert.Single(fetched.Rules);
        Assert.Equal(ifaceGuid, fetched.Rules[0].InterfaceGuid);
    }

    [Fact]
    public async Task SetActiveAndClearActive_WorksCorrectly()
    {
        var presets = await _repo.GetAllAsync();
        var gaming = presets.First(p => p.Name == "Gaming");

        await _repo.SetActiveAsync(gaming.Id);
        var active = await _repo.GetActiveAsync();
        Assert.NotNull(active);
        Assert.Equal(gaming.Id, active.Id);

        await _repo.ClearActiveAsync();
        var none = await _repo.GetActiveAsync();
        Assert.Null(none);
    }

    [Fact]
    public async Task Delete_CannotDeleteBuiltInPreset()
    {
        var presets = await _repo.GetAllAsync();
        var gaming = presets.First(p => p.Name == "Gaming");

        await _repo.DeleteAsync(gaming.Id);
        var stillExists = await _repo.GetByIdAsync(gaming.Id);
        Assert.NotNull(stillExists);
    }
}
