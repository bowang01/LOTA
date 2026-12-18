using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LOTAWeb.Areas.Identity.Pages.Account.Manage;

// Keep Identity's generated URLs working. The React client checks the authenticated
// session, including whether a first-login password change is mandatory.
[AllowAnonymous]
public class ChangePasswordModel(IConfiguration configuration) : PageModel
{
    public IActionResult OnGet() => RedirectToForm();
    public IActionResult OnPost() => RedirectToForm();

    private IActionResult RedirectToForm()
    {
        var origin = configuration["FrontendOrigin"]?.TrimEnd('/');
        return Redirect($"{origin}/change-password");
    }
}
