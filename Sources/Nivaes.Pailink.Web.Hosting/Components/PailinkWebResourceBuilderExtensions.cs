using System.Text.Json;
using Aspire.Hosting.ApplicationModel;
using Microsoft.JSInterop;
using OpenTelemetry;

// Put extensions in the Aspire.Hosting namespace to ease discovery as referencing
// the Aspire hosting package automatically adds this namespace.
namespace Aspire.Hosting;

public static class PailinkWebResourceBuilderExtensions
{
    private const string ContextPath = "../..";
    private const string ProjectDir = "Sources/Web/Nivaes.Pailink.Web";
    private const string Project = "Nivaes.Pailink.Web.csproj";
    private const string Registry = "docker.io";
    internal const string Image = "nivaes/pailink.web";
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
        var imageVersion = GetSdkVersion(builder);
        var sdkVersion = imageVersion.ToString(2);
        var runtimeVersion = imageVersion.ToString(2);

        // The AddResource method is a core API within Aspire and is
        // used by resource developers to wrap a custom resource in an
        // IResourceBuilder<T> instance. Extension methods to customize
        // the resource (if any exist) target the builder interface.
        var resource = new PailinkWebResource(name);

        //builder.AddDotnetProject("www", @"..\..\Sources\Web\Nivaes.Pailink.Web\Nivaes.Pailink.Web.csproj")
        //        .WithHttpHealthCheck("/health")
        //        .WithReference(appWebApi).WaitFor(appWebApi);

        var resourceBuilder = builder.AddResource(resource)
                      .WithImage(Image)
                      //.WithImageRegistry(Registry)
                      //.WithImageTag(Tag)
                      //#region Define Dockerfile
                      //.WithDockerfile(
                      //      contextPath: "../..",
                      //      dockerfilePath: "Sources/Web/Nivaes.Pailink.Web/Dockerfile")
                      //#endregion
        #region BaseImages
                      .WithDockerfileBaseImage(
                            //buildImage: $"mcr.microsoft.com/dotnet/sdk:{sdkVersion}-alpine",
                            //runtimeImage: $"mcr.microsoft.com/dotnet/aspnet:{runtimeVersion}-alpine")
                            buildImage: $"mcr.microsoft.com/dotnet/sdk:{sdkVersion}",
                            runtimeImage: $"mcr.microsoft.com/dotnet/aspnet:{runtimeVersion}")

        #endregion
        #region DockerFileBuilder
                      .WithDockerfileBuilder("../..", context =>
                      {
                          var images = Images(context.Resource);
                          var docker = context.Builder;

                          // BASE
                          docker.From(images.RuntimeImage ?? throw new Exception("Runtime image not define"), "base")
                              .User("$APP_UID")
                              .WorkDir("/app")
                              .Expose(8080)
                              .Expose(8081);

                          // BUILD
                          docker.From(images.BuildImage ?? throw new Exception("Build image not define"), "build")
                              .Arg("BUILD_CONFIGURATION", "Release")
                              .WorkDir("/src")
                              .Copy("Directory.Packages.props", ".")
                              .Copy("Directory.Build.props", ".")
                              .Copy("Directory.Build.targets", ".")
                              .Copy($"{ProjectDir}/{Project}", $"{ProjectDir}/")
                              .Run($"dotnet restore ./{ProjectDir}/{Project}")
                              .Copy(".", ".")
                              .WorkDir($"/src/{ProjectDir}")
                              .Run($"dotnet build ./{Project} -c $BUILD_CONFIGURATION -o /app/build");

                          // PUBLISH
                          docker.From("build", "publish")
                              .Arg("BUILD_CONFIGURATION", "Release")
                              .Run($"dotnet publish ./{Project} -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false");

                          // FINAL
                          docker.From("base", "final")
                              .WorkDir("/app")
                              .CopyFrom("publish", "/app/publish", ".")
                              .Entrypoint(["dotnet", "Nivaes.Pailink.Web.dll"]);
                      })
        #endregion

                      //.WithDockerfileBaseImage()
                      //.WithDockerfileBuilder()
                      //.WithDockerfileFactory()

                      .WithHttpEndpoint(
                          targetPort: 8080,
                          port: httpPort,
                          name: PailinkWebResource.HttpEndpointName)
                      .WithHttpsEndpoint(
                          targetPort: 8081,
                          port: httpsPort,
                          name: PailinkWebResource.HttpsEndpointName);

        var dockerfile = resourceBuilder.Resource.Annotations
            .OfType<DockerfileBuildAnnotation>()
            .Single();

        dockerfile.ImageName = Image;
        dockerfile.ImageTag = Tag;

        return resourceBuilder;
    }

    private static Version GetSdkVersion(
        IDistributedApplicationBuilder builder)
    {
        var globalJsonPath = Path.GetFullPath(
            Path.Combine(builder.AppHostDirectory, ContextPath, "global.json"));

        using var document = JsonDocument.Parse(
            File.ReadAllText(globalJsonPath),
            new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });

        var version = document.RootElement
            .GetProperty("sdk")
            .GetProperty("version")
            .GetString();

        return Version.Parse(version!);
    }
}
