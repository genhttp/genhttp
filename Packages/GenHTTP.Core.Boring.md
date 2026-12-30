# GenHTTP.Core.Boring

This package provides the basic dependencies
required to run a GenHTTP application using
Boring as a server engine, on Linux.

Please refer to [the documentation](https://genhttp.org/documentation/)
for tutorials, template projects and other examples.

```csharp
using GenHTTP.Engine.Boring;

using GenHTTP.Modules.IO;
using GenHTTP.Modules.Practices;

var content = Content.From(Resource.FromString("Hello World!"));

await Host.Create()
          .Handler(content)
          .Defaults()
          .RunAsync(); // or StartAsync() for non-blocking
```
