using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion.Serializers;

using Strings = GenHTTP.Modules.IO.Strings;

namespace GenHTTP.Modules.Inspection.Concern;

public sealed class InspectionConcern : IConcern
{
    private static readonly ByteString InspectInstruction = new("inspect");

    #region Get-/Setters

    public IHandler Content { get; }

    public SerializationRegistry Serialization { get; }

    #endregion

    #region Initialization

    public InspectionConcern(IHandler content, SerializationRegistry serialization)
    {
        Content = content;
        Serialization = serialization;
    }

    #endregion

    #region Functionality

    public ValueTask PrepareAsync(IServer server) => Content.PrepareAsync(server);

    public async ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        if (request.Header.Query.ContainsKey(InspectInstruction))
        {
            var accepted = request.Header.Headers.GetEntry(KnownHeaders.Accept).PreAllocate(request);

            var response = await Content.HandleAsync(request);

            var server = request.Server;

            var header = request.Header;

            var target = header.Target;

            var responseContent = response?.Content;

            var model = new InspectionModel(
                new ServerModel(
                    server.Version,
                    server.Development,
                    server.Handler.ToString(),
                    server.EndPoints.Select(e => new EndPointModel(e.Port, e.Address?.ToString(), e.Secure, e == request.EndPoint)).ToList()
                ),
                new ClientModel(request.Client.Protocol, request.Client.Address?.ToString()),
                new RequestModel(
                    header.Protocol.ToString(),
                    header.Method.ToString(),
                    header.Path.ToString(),
                    new TargetModel(target.Current?.ToString(), target.HasTrailingSlash, target.IsLast),
                    GetList(header.Headers),
                    GetList(header.Query)
                ),
                (response != null) ? new ResponseModel(
                    response.Status,
                    response.Mode,
                    GetList(response.Headers),
                    (responseContent != null) ? new ContentModel(responseContent.Length, responseContent.Type?.ToString(), await responseContent.CalculateChecksumAsync()) : null
                ) : null
            );

            var format = Serialization.GetSerialization(request, accepted);

            if (format == null)
            {
                return request.Respond()
                              .Status(ResponseStatus.UnsupportedMediaType)
                              .Content(new Strings.StringContent("Unable to find serializer for requested format"))
                              .Build();
            }

            return (await format.SerializeAsync(request, model)).Build();
        }

        return await Content.HandleAsync(request);
    }

    private static List<KeyValuePair<string, string>> GetList(IKeyValueList list)
    {
        var result = new List<KeyValuePair<string, string>>();

        for (var i = 0; i < list.Count; i++)
        {
            var entry = list.GetStringEntry(i);

            result.Add(new(entry.Key.ToString(), entry.Value.ToString()));
        }

        return result;
    }

    #endregion

}
