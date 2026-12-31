using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Localization.Routing;
using Nivaes.Pailink.AspNetCore.Services;

namespace Nivaes.Pailink.Web;

public class Program
{
    public static void Main(string[] args)
    {
        var cultures = new[] { "en", "es", "fr" };

        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddHealthChecks();

        builder.AddServiceDefaults();

        //builder.Services.AddPortableObjectLocalization();
        builder.Services.AddPortableObjectLocalization(options =>
        {
            options.ResourcesPath = "Localization";
        });
        //builder.Services.AddSingleton<ILocalizationFileLocationProvider, RecursivePoFileLocationProvider>();

        builder.Services
            .Configure<RequestLocalizationOptions>(options =>
            {
                options.SetDefaultCulture(cultures[0])
                       .AddSupportedCultures(cultures)
                       .AddSupportedUICultures(cultures);

                options.RequestCultureProviders = new List<IRequestCultureProvider>
                {
                    new RouteDataRequestCultureProvider
                    {
                        RouteDataStringKey = "culture",
                        UIRouteDataStringKey = "culture"
                    },

                    new CookieRequestCultureProvider(),

                    new AcceptLanguageHeaderRequestCultureProvider()
                };
            });

        // Add services to the container.
        builder.Services
            .AddRazorPages()
            .AddViewLocalization()
            .AddRazorPagesOptions(options =>
            {
                 // 👉 Hace que TODAS las páginas tengan /{culture}/...
                 options.Conventions.AddFolderRouteModelConvention("/", model =>
                 {
                     foreach (var selector in model.Selectors)
                     {
                         selector.AttributeRouteModel?.Template =
                             "{culture:regex(^en|es|fr$)}/" +
                             selector.AttributeRouteModel.Template;
                     }
                 });
            });

        var app = builder.Build();

        app.MapDefaultEndpoints();

        // Configure the HTTP request pipeline.
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        app.UseRouting();

        app.UseRequestLocalization();

        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "";

            // Si ya tiene cultura en la URL → no hacer nada
            var hasCulture = cultures.Any(c =>
                path.StartsWith($"/{c}", StringComparison.OrdinalIgnoreCase));

            if (!hasCulture && path == "/")
            {
                // Cultura detectada por RequestLocalization
                var cultureFeature = context.Features
                    .Get<Microsoft.AspNetCore.Localization.IRequestCultureFeature>();

                var browserCulture = cultureFeature?.RequestCulture.Culture.TwoLetterISOLanguageName;

                // Fallback si no está soportada
                if (browserCulture == null || !cultures.Contains(browserCulture))
                    browserCulture = cultures[0];

                context.Response.Redirect($"/{browserCulture}");
                return;
            }

            await next();
        });

        app.UseAuthorization();

        app.MapStaticAssets();
        app.MapRazorPages()
           .WithStaticAssets();

        app.Run();
    }
}
