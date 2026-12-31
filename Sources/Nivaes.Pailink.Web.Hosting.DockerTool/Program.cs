using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;

//if (args.Length != 1) 
//    throw new ArgumentException("Indica el archivo de salida.");

var root = Directory.GetCurrentDirectory();

var app = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
{
    ProjectDirectory = Path.Combine(root, "Orchestration", "Nivaes.Pailink.AppHost"),
    DisableDashboard = true
});

var www = app.AddPailinkWeb("www").Resource;

var build = www.Annotations.OfType<DockerfileBuildAnnotation>().Single();

var generate = build.DockerfileFactory ?? throw new InvalidOperationException("Falta WithDockerfileBuilder para www.");

await using var services = app.Services.BuildServiceProvider();

var text = await generate(new DockerfileFactoryContext
{
    Resource = www,
    Services = services,
    CancellationToken = CancellationToken.None
});

if (string.IsNullOrWhiteSpace(text)) 
    throw new InvalidOperationException("Dockerfile empty.");

await File.WriteAllTextAsync(/*args[0]*/"Dockerfile" , text);
