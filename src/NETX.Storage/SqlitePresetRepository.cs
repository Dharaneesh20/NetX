using Microsoft.Data.Sqlite;
using Dapper;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using System.Text.Json;

namespace NETX.Storage;

/// <summary>SQLite-backed preset repository with Dapper.</summary>
public sealed class SqlitePresetRepository : IPresetRepository, IAsyncDisposable
{
    private readonly string _dbPath;
    private SqliteConnection? _conn;

    static SqlitePresetRepository()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    public SqlitePresetRepository(string? dbPath = null)
    {
        _dbPath = dbPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NETX", "netx.db");
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);
        _conn = new SqliteConnection($"Data Source={_dbPath}");
        await _conn.OpenAsync(ct);
        await ApplyMigrationsAsync(ct);
        await SeedBuiltInsAsync(ct);
    }

    private async Task ApplyMigrationsAsync(CancellationToken ct)
    {
        await _conn!.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS __migrations (
                version INTEGER PRIMARY KEY,
                applied_at TEXT NOT NULL
            );
            """);

        var applied = (await Conn.QueryAsync<int>("SELECT version FROM __migrations")).ToHashSet();

        // Migration 1: initial schema
        if (!applied.Contains(1))
        {
            await Conn.ExecuteAsync("""
                CREATE TABLE presets (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    description TEXT,
                    icon_glyph TEXT,
                    is_built_in INTEGER NOT NULL DEFAULT 0,
                    is_active INTEGER NOT NULL DEFAULT 0,
                    created_at TEXT NOT NULL,
                    modified_at TEXT NOT NULL
                );

                CREATE TABLE routing_rules (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    preset_id INTEGER NOT NULL REFERENCES presets(id) ON DELETE CASCADE,
                    app_id TEXT NOT NULL,
                    interface_guid TEXT NOT NULL,
                    action INTEGER NOT NULL DEFAULT 0
                );

                CREATE TABLE network_aliases (
                    interface_guid TEXT PRIMARY KEY,
                    alias TEXT NOT NULL
                );

                CREATE TABLE user_preferences (
                    key TEXT PRIMARY KEY,
                    value TEXT
                );

                INSERT INTO __migrations VALUES (1, datetime('now'));
                """);
        }
    }

    private async Task SeedBuiltInsAsync(CancellationToken ct)
    {
        var count = await _conn!.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM presets WHERE is_built_in = 1");
        if (count > 0) return;

        var now = DateTime.UtcNow.ToString("O");
        // Built-in skeleton presets (rules populated by user choosing interfaces)
        await Conn.ExecuteAsync("""
            INSERT INTO presets (name, description, icon_glyph, is_built_in, is_active, created_at, modified_at)
            VALUES
              ('Gaming',       'Route gaming apps through your fastest interface', '🎮', 1, 0, @now, @now),
              ('Work',         'Route productivity apps through a stable connection', '💼', 1, 0, @now, @now),
              ('Entertainment','Stream music & video over Wi-Fi', '🎵', 1, 0, @now, @now);
            """, new { now });
    }

    private SqliteConnection Conn =>
        _conn ?? throw new InvalidOperationException("Call InitializeAsync first.");

    public async Task<IReadOnlyList<Preset>> GetAllAsync(CancellationToken ct = default)
    {
        var presets = (await Conn.QueryAsync<PresetRow>("SELECT * FROM presets ORDER BY is_built_in DESC, name")).ToList();
        var rules = (await Conn.QueryAsync<RuleRow>("SELECT * FROM routing_rules")).ToList();
        return presets.Select(p => ToPreset(p, rules)).ToList();
    }

    public async Task<Preset?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var row = await Conn.QueryFirstOrDefaultAsync<PresetRow>(
            "SELECT * FROM presets WHERE id = @id", new { id });
        if (row is null) return null;
        var rules = (await Conn.QueryAsync<RuleRow>(
            "SELECT * FROM routing_rules WHERE preset_id = @id", new { id })).ToList();
        return ToPreset(row, rules);
    }

    public async Task<Preset> CreateAsync(Preset preset, CancellationToken ct = default)
    {
        preset.CreatedAt = preset.ModifiedAt = DateTime.UtcNow;
        preset.Id = await Conn.ExecuteScalarAsync<int>("""
            INSERT INTO presets (name,description,icon_glyph,is_built_in,is_active,created_at,modified_at)
            VALUES (@Name,@Description,@IconGlyph,@IsBuiltIn,@IsActive,@CreatedAt,@ModifiedAt);
            SELECT last_insert_rowid();
            """, new
        {
            preset.Name, preset.Description, preset.IconGlyph,
            IsBuiltIn = preset.IsBuiltIn ? 1 : 0, IsActive = preset.IsActive ? 1 : 0,
            CreatedAt = preset.CreatedAt.ToString("O"), ModifiedAt = preset.ModifiedAt.ToString("O")
        });
        await SaveRulesAsync(preset.Id, preset.Rules);
        return preset;
    }

    public async Task UpdateAsync(Preset preset, CancellationToken ct = default)
    {
        preset.ModifiedAt = DateTime.UtcNow;
        await Conn.ExecuteAsync("""
            UPDATE presets SET name=@Name, description=@Description, icon_glyph=@IconGlyph,
            is_active=@IsActive, modified_at=@ModifiedAt WHERE id=@Id
            """, new
        {
            preset.Name, preset.Description, preset.IconGlyph,
            IsActive = preset.IsActive ? 1 : 0,
            ModifiedAt = preset.ModifiedAt.ToString("O"), preset.Id
        });
        await Conn.ExecuteAsync("DELETE FROM routing_rules WHERE preset_id = @Id", new { preset.Id });
        await SaveRulesAsync(preset.Id, preset.Rules);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        // Don't allow deleting built-ins
        await Conn.ExecuteAsync(
            "DELETE FROM presets WHERE id = @id AND is_built_in = 0", new { id });
    }

    public async Task<Preset?> GetActiveAsync(CancellationToken ct = default)
    {
        var row = await Conn.QueryFirstOrDefaultAsync<PresetRow>(
            "SELECT * FROM presets WHERE is_active = 1 LIMIT 1");
        if (row is null) return null;
        var rules = (await Conn.QueryAsync<RuleRow>(
            "SELECT * FROM routing_rules WHERE preset_id = @id", new { id = row.Id })).ToList();
        return ToPreset(row, rules);
    }

    public async Task SetActiveAsync(int id, CancellationToken ct = default)
    {
        await Conn.ExecuteAsync("UPDATE presets SET is_active = 0");
        await Conn.ExecuteAsync("UPDATE presets SET is_active = 1 WHERE id = @id", new { id });
    }

    public async Task ClearActiveAsync(CancellationToken ct = default) =>
        await Conn.ExecuteAsync("UPDATE presets SET is_active = 0");

    public async Task SaveNetworkAliasAsync(Guid interfaceGuid, string alias, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(alias))
        {
            await Conn.ExecuteAsync("DELETE FROM network_aliases WHERE interface_guid = @Guid",
                new { Guid = interfaceGuid.ToString() });
        }
        else
        {
            await Conn.ExecuteAsync("""
                INSERT INTO network_aliases (interface_guid, alias)
                VALUES (@Guid, @Alias)
                ON CONFLICT(interface_guid) DO UPDATE SET alias = @Alias
                """, new { Guid = interfaceGuid.ToString(), Alias = alias.Trim() });
        }
    }

    public async Task<Dictionary<Guid, string>> GetNetworkAliasesAsync(CancellationToken ct = default)
    {
        var rows = await Conn.QueryAsync<AliasRow>("SELECT interface_guid, alias FROM network_aliases");
        var dict = new Dictionary<Guid, string>();
        foreach (var r in rows)
        {
            if (Guid.TryParse(r.InterfaceGuid, out var g))
                dict[g] = r.Alias;
        }
        return dict;
    }

    private sealed class AliasRow
    {
        public string InterfaceGuid { get; set; } = string.Empty;
        public string Alias { get; set; } = string.Empty;
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private async Task SaveRulesAsync(int presetId, List<RoutingRule> rules)
    {
        foreach (var r in rules)
        {
            await Conn.ExecuteAsync("""
                INSERT INTO routing_rules (preset_id, app_id, interface_guid, action)
                VALUES (@PresetId, @AppId, @InterfaceGuid, @Action)
                """, new
            {
                PresetId = presetId,
                r.AppId,
                InterfaceGuid = r.InterfaceGuid.ToString(),
                Action = (int)r.Action,
            });
        }
    }

    private static Preset ToPreset(PresetRow p, IEnumerable<RuleRow> allRules) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Description = p.Description,
        IconGlyph = p.IconGlyph,
        IsBuiltIn = p.IsBuiltIn == 1,
        IsActive = p.IsActive == 1,
        CreatedAt = DateTime.Parse(p.CreatedAt),
        ModifiedAt = DateTime.Parse(p.ModifiedAt),
        Rules = allRules
            .Where(r => r.PresetId == p.Id)
            .Select(r => new RoutingRule
            {
                Id = r.Id,
                PresetId = r.PresetId,
                AppId = r.AppId,
                InterfaceGuid = Guid.Parse(r.InterfaceGuid),
                Action = (RuleAction)r.Action,
            }).ToList()
    };

    // ── Dapper row types ──────────────────────────────────────────────────────
    private sealed class PresetRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? IconGlyph { get; set; }
        public int IsBuiltIn { get; set; }
        public int IsActive { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
        public string ModifiedAt { get; set; } = string.Empty;
    }

    private sealed class RuleRow
    {
        public int Id { get; set; }
        public int PresetId { get; set; }
        public string AppId { get; set; } = string.Empty;
        public string InterfaceGuid { get; set; } = string.Empty;
        public int Action { get; set; }
    }

    public async ValueTask DisposeAsync()
    {
        if (_conn is not null) await _conn.DisposeAsync();
    }
}
