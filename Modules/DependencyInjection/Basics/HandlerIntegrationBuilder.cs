using System.Diagnostics.CodeAnalysis;

using GenHTTP.Api.Content;

namespace GenHTTP.Modules.DependencyInjection.Basics;

internal sealed class HandlerIntegrationBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T> : IHandlerBuilder where T : class, IDependentHandler
{

    public IHandler Build() => new HandlerIntegration<T>();

}
