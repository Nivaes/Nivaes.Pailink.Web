using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
internal static class Program
{
    private const string ContextPath = "../..";
    private const string ProjectDir = "Sources/Nivaes.Pailink.Web";
    private const string Project = "Nivaes.Pailink.Web.csproj";
    private const string Registry = "docker.io";
    internal const string Image = "nivaes/pailink.web";
    private const string Tag = "0.0.1";
    //private const string Tag = "latest";

    static async Task Main(string[] args)
    {
        var builder = DistributedApplication.CreateBuilder(args);
        builder.GenerateImage("web");

        builder.Build().Run();

        //var root = Directory.GetCurrentDirectory();
        //GenerateImage(root, "Web");

        //var app = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
        //{
        //    ProjectDirectory = Path.Combine(root, "Orchestration", "Nivaes.Pailink.AppHost"),
        //    DisableDashboard = true
        //});

        //var www = app.GenerateImage("www");
        //app.Build();

        //var build = www.Resource.Annotations.OfType<DockerfileBuildAnnotation>().Single();


        //var generate = build.DockerfileFactory ?? throw new InvalidOperationException("Falta WithDockerfileBuilder para www.");

        //await using var services = app.Services.BuildServiceProvider();

        //var text = await generate(new DockerfileFactoryContext
        //{
        //    Resource = www,
        //    Services = services,
        //    CancellationToken = CancellationToken.None
        //});

        //if (string.IsNullOrWhiteSpace(text))
        //    throw new InvalidOperationException("Dockerfile empty.");

        //await File.WriteAllTextAsync("Dockerfile", text);

        Console.WriteLine($"Create image {Image}:{Tag}");
    }

    private static DockerfileBaseImageAnnotation Images(IResource resource) =>
       resource.Annotations.OfType<DockerfileBaseImageAnnotation>().Last();

    [AspireExport]
    private static IResourceBuilder<PailinkWebResource> GenerateImage(
        this IDistributedApplicationBuilder builder,
        [ResourceName] string name,
        int? httpPort = null,
        int? httpsPort = null)
    {
        var imageVersion = GetSdkVersion(builder);
        var sdkVersion = imageVersion.ToString(2);
        var runtimeVersion = imageVersion.ToString(2);

        var resource = new PailinkWebResource(name);

        var resourceBuilder = builder.AddResource(resource)
            .WithImage(Image)
               
            .WithDockerfileBaseImage(
                //buildImage: $"mcr.microsoft.com/dotnet/sdk:{sdkVersion}-alpine",
                //runtimeImage: $"mcr.microsoft.com/dotnet/aspnet:{runtimeVersion}-alpine")
                buildImage: $"mcr.microsoft.com/dotnet/sdk:{sdkVersion}",
                runtimeImage: $"mcr.microsoft.com/dotnet/aspnet:{runtimeVersion}")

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
        var path = FindGlobalJson();

        using var document = JsonDocument.Parse(
            File.ReadAllText(path));

        var version = document.RootElement
            .GetProperty("sdk")
            .GetProperty("version")
            .GetString()
             ?? throw new InvalidOperationException("SDK version not found.");

        return Version.Parse(version!);
    }

    private static string FindGlobalJson()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName, "global.json");

            if (File.Exists(path))
                return path;

            directory = directory.Parent;
        }

        throw new FileNotFoundException("File global.json not found.");
    }
}