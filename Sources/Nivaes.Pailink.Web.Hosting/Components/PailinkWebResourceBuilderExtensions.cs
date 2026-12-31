using System.Text.Json;
using Aspire.Hosting.ApplicationModel;
using Microsoft.JSInterop;
using OpenTelemetry;

// Put extensions in the Aspire.Hosting namespace to ease discovery as referencing
// the Aspire hosting package automatically adds this namespace.
namespace Aspire.Hosting;

public static class PailinkWebResourceBuilderExtensions
{
    internal const string Image = "nivaes/pailink.web";
    //private const string Registry = "docker.io";
    private const string Tag = "0.0.1";
    //private const string Tag = "latest";


    private static DockerfileBaseImageAnnotation Images(IResource resource) =>
       resource.Annotations.OfType<DockerfileBaseImageAnnotation>().Last();

    /// <summary>
    /// Adds the <see cref="PailinkWebResource"/> to the given
    /// <paramref name="builder"/> instance.
    /// </summary>
    /// <param name="builder">The <see cref="IDistributedApplicationBuilder"/>.</param>
    /// <param name="name">The name of the resource.</param>
    /// <param name="httpPort">The HTTP port.</param>
    /// <param name="httpsPort">The HTTPS port.</param>
    /// <returns>
    /// An <see cref="IResourceBuilder{MailDevResource}"/> instance that
    /// represents the added MailDev resource.
    /// </returns>
    [AspireExport]
    public static IResourceBuilder<PailinkWebResource> AddPailinkWeb(
        this IDistributedApplicationBuilder builder,
        [ResourceName] string name,
        int? httpPort = null,
        int? httpsPort = null)
    {
        var resource = new PailinkWebResource(name);

        var resourceBuilder = builder.AddResource(resource)
                      .WithImage(Image)
                      //.WithImageRegistry(Registry)
                      .WithImageTag(Tag)
                      .WithHttpEndpoint(
                          targetPort: 8080,
                          port: httpPort,
                          name: PailinkWebResource.HttpEndpointName)
                      .WithHttpsEndpoint(
                          targetPort: 8081,
                          port: httpsPort,
                          name: PailinkWebResource.HttpsEndpointName);

        return resourceBuilder;
    }
}
