namespace NETX.Contracts.Models;

/// <summary>A saved collection of app→network assignments.</summary>
public class Preset
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? IconGlyph { get; set; }          // Fluent icon glyph character
    public bool IsBuiltIn { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }
    public List<RoutingRule> Rules { get; set; } = [];
}

/// <summary>One app → one interface assignment within a preset.</summary>
public class RoutingRule
{
    public int Id { get; set; }
    public int PresetId { get; set; }
    public string AppId { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public Guid InterfaceGuid { get; set; }
    public RuleAction Action { get; set; } = RuleAction.Route;
}

public enum RuleAction
{
    Route,     // send through the specified interface
    Block      // kill-switch: block traffic if interface unavailable
}
