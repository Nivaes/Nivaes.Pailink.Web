using System.Text.Json;
using CommandLine;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    private const string ContextPath = "../..";
    private const string ProjectDir = "Sources/Nivaes.Pailink.Web";
    private const string Project = "Nivaes.Pailink.Web.csproj";
    private const string Registry = "docker.io";

    public class Options
    {
        [Option('n', "name", Required = false, HelpText = "Name of image.", Default = "nivaes/pailink.web")]
        public string? Image { get; set;}

        [Option('t', "tag", Required = false, HelpText = "Tag of image.", Default = "0.0.1")]
        public string? Tag { get; set; }

        [Option('l', "latest", Required = false, HelpText = "Generate latest version.", Default = false)]
        public bool Latest { get; set; }

        [Option("httpport", Required = false, HelpText = "Port of http of image.")]
        public int? HttpPort { get; set; }

        [Option("httpsport", Required = false, HelpText = "Port of http of image.")]
        public int? HttpsPort { get; set; }
    }

    static async Task<int> Main(string[] args)
    {

        return await CommandLine.Parser.Default.ParseArguments<Options>(args)
            .MapResult(
              async (Options options) => await Build(options),
              errs => Task.FromResult(1));
    }

    static async Task<int> Build(Options options)
    {
        using var cts = new CancellationTokenSource();

        var builder = DistributedApplication.CreateBuilder();

        var projectWeb = builder.GenerateImage("web", options);

        await using var app = builder.Build();

        var loggerService = app.Services
            .GetRequiredService<ResourceLoggerService>();

        var notificationService = app.Services
            .GetRequiredService<ResourceNotificationService>();

        var logsTask = WatchLogsAsync(
            notificationService,
            loggerService,
            projectWeb.Resource,
            cts.Token);

        try
        {
            await app.StartAsync(cts.Token);

            await notificationService.WaitForResourceAsync(
                projectWeb.Resource.Name,
                KnownResourceStates.Running,
                cts.Token);

            // Esperar a que la aplicación esté preparada.
            await notificationService.WaitForResourceHealthyAsync(
                projectWeb.Resource.Name,
                cts.Token);

            Console.WriteLine($"Created image {options.Image}:{options.Tag}");

            return 0;
        }
        finally
        {
            try
            {
                // Detener Aspire mientras seguimos capturando logs.
                await app.StopAsync();
            }
            finally
            {
                await cts.CancelAsync();

                try
                {
                    await logsTask;
                }
                catch (OperationCanceledException)
                {
                }
            }            
        }
    }

    private static async Task WatchLogsAsync(
        ResourceNotificationService notificationService,
        ResourceLoggerService loggerService,
        IResource resource,
        CancellationToken cancellationToken)
    {
        await foreach (var notification in notificationService
            .WatchAsync(cancellationToken))
        {
            if (notification.Resource.Name != resource.Name)
                continue;

            var resourceId = notification.ResourceId;

            await foreach (var batch in loggerService
                .WatchAsync(resourceId)
                .WithCancellation(cancellationToken))
            {
                foreach (var log in batch)
                {
                    if (log.IsErrorMessage)
                    {
                        Console.Error.WriteColor("ImageTool:", ConsoleColor.Red);
                        Console.Error.WriteLine(log.Content);
                    }
                    else
                    {
                        Console.Out.WriteColor("ImageTool:", ConsoleColor.Green);
                        Console.Out.WriteLine(log.Content);
                    }
                }
            }

            break;
        }
    }

    private static DockerfileBaseImageAnnotation Images(
        IResource resource) =>
        resource.Annotations
            .OfType<DockerfileBaseImageAnnotation>()
            .Last();

    [AspireExport]
    private static IResourceBuilder<PailinkWebResource> GenerateImage(
        this IDistributedApplicationBuilder builder,
        [ResourceName] string name,
        Options options)
    {
        var imageVersion = GetSdkVersion(builder);

        var sdkVersion = imageVersion.ToString(2);
        var runtimeVersion = imageVersion.ToString(2);

        var resource = new PailinkWebResource(name);

        var resourceBuilder = builder.AddResource(resource)
            .WithImage(options.Image!)

            .WithDockerfileBaseImage(
                buildImage:
                    $"mcr.microsoft.com/dotnet/sdk:{sdkVersion}",
                runtimeImage:
                    $"mcr.microsoft.com/dotnet/aspnet:{runtimeVersion}")

            .WithDockerfileBuilder(ContextPath, context =>
            {
                var images = Images(context.Resource);
                var docker = context.Builder;

                // BASE
                docker.From(
                        images.RuntimeImage
                            ?? throw new Exception(
                                "Runtime image not defined"),
                        "base")
                    .User("$APP_UID")
                    .WorkDir("/app")
                    .Expose(8080)
                    .Expose(8081);

                // BUILD
                docker.From(
                        images.BuildImage
                            ?? throw new Exception(
                                "Build image not defined"),
                        "build")
                    .Arg("BUILD_CONFIGURATION", "Release")
                    .WorkDir("/src")
                    .Copy("Directory.Packages.props", ".")
                    .Copy("Directory.Build.props", ".")
                    .Copy("Directory.Build.targets", ".")
                    .Copy($"{ProjectDir}/{Project}", $"{ProjectDir}/")
                    .Run($"dotnet restore ./{ProjectDir}/{Project}")
                    .Copy(".", ".")
                    .WorkDir($"/src/{ProjectDir}")
                    .Run(
                        $"dotnet build ./{Project} " +
                        "-c $BUILD_CONFIGURATION -o /app/build");

                // PUBLISH
                docker.From("build", "publish")
                    .Arg("BUILD_CONFIGURATION", "Release")
                    .Run(
                        $"dotnet publish ./{Project} " +
                        "-c $BUILD_CONFIGURATION " +
                        "-o /app/publish /p:UseAppHost=false");

                // FINAL
                docker.From("base", "final")
                    .WorkDir("/app")
                    .CopyFrom("publish", "/app/publish", ".")
                    .Entrypoint(["dotnet", "Nivaes.Pailink.Web.dll"]);
            })
            .WithHttpEndpoint(
                targetPort: 8080,
                port: options.HttpPort,
                name: PailinkWebResource.HttpEndpointName)
            .WithHttpsEndpoint(
                targetPort: 8081,
                port: options.HttpsPort,
                name: PailinkWebResource.HttpsEndpointName);

        var dockerfile = resourceBuilder.Resource.Annotations
            .OfType<DockerfileBuildAnnotation>()
            .Single();

        dockerfile.ImageName = options.Image;
        dockerfile.ImageTag = options.Tag;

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
            ?? throw new InvalidOperationException(
                "SDK version not found.");

        return Version.Parse(version.Split('-')[0]);
    }

    private static string FindGlobalJson()
    {
        var directory = new DirectoryInfo(
            AppContext.BaseDirectory);

        while (directory is not null)
        {
            var path = Path.Combine(
                directory.FullName,
                "global.json");

            if (File.Exists(path))
                return path;

            directory = directory.Parent;
        }

        throw new FileNotFoundException(
            "File global.json not found.");
    }

    private static void WriteColor(this TextWriter writer,
            string message,
            ConsoleColor color)
    {
        var previousColor = Console.ForegroundColor;

        try
        {
            Console.ForegroundColor = color;
            Console.Write(message);
        }
        finally
        {
            Console.ForegroundColor = previousColor;
        }
    }
}