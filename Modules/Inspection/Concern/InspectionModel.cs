using System.Text.Json.Serialization;

using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.Inspection.Concern;

internal sealed record InspectionModel(ServerModel Server, ClientModel Client, RequestModel Request, ResponseModel? Response);

internal sealed record ServerModel(string Version, bool Development, string? Handler, List<EndPointModel> Endpoints);

internal sealed record EndPointModel(ushort Port, string? IPAddress, bool Secure, bool RequestSource);

internal sealed record ClientModel(ClientProtocol? Protocol, string? IPAddress);

internal sealed record RequestModel(string Protocol, string Method, string Path, TargetModel Target, List<KeyValuePair<string, string>> Headers, List<KeyValuePair<string, string>> Query);

internal sealed record TargetModel(string? Current, bool TrailingSlash, bool Last);

internal sealed record ResponseModel(ResponseStatus Status, Connection Mode, List<KeyValuePair<string, string>> Headers, ContentModel? Content);

internal sealed record ContentModel(ulong? Length, string? Type, ulong? Checksum);

[JsonSerializable(typeof(InspectionModel))]
internal sealed partial class InspectionContext : JsonSerializerContext;
