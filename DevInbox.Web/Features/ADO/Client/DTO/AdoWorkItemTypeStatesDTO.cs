using System.Text.Json.Serialization;

namespace DevInbox.Web.Features.ADO.Client.DTO;

/// <summary>Response shape of <c>GET {project}/_apis/wit/workitemtypes/{type}/states</c>.</summary>
public sealed class AdoWorkItemTypeStatesResponseDTO
{
    [JsonPropertyName("value")]
    public List<AdoWorkItemTypeStateDTO> Value { get; set; } = [];
}

/// <summary>
/// One state of a work item type. <see cref="Category"/> is the process-independent grouping
/// (Proposed, InProgress, Resolved, Completed, Removed) — unlike <see cref="Name"/>, which is
/// free-form per process template and can be customized.
/// </summary>
public sealed class AdoWorkItemTypeStateDTO
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string? Category { get; set; }
}
