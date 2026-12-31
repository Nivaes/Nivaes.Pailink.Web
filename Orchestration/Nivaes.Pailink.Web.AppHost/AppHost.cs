using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("www", @"..\..\Sources\Nivaes.Pailink.Web\Nivaes.Pailink.Web.csproj")
                .WithHttpHealthCheck("/health");
                //.WithReference(appWebApi).WaitFor(appWebApi);

builder.Build().Run();