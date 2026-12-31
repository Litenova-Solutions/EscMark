using System.Text.Json.Serialization;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Settings;

/// <summary>
/// Source-generated AOT JSON serialization context for <see cref="WorkbenchSettings"/>.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(WorkbenchSettings))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(List<string>))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
