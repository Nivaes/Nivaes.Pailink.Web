using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Localization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Nivaes.Pailink.Web.Pages;

public class IndexModel : PageModel
{
    private readonly IHtmlLocalizer<IndexModel> _localizer;

    public IndexModel(IHtmlLocalizer<IndexModel> localizer)
    {
        _localizer = localizer;
    }

    public void OnGet()
    {

    }
}
