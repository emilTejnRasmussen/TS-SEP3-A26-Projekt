namespace WebApp.Components.Components;

public static class AuthNavigationHelper
{
    public static string GetLoginUrl(string? returnUrl)
    {
        return BuildUrl("/login", returnUrl);
    }

    public static string GetRegisterUrl(string? returnUrl)
    {
        return BuildUrl("/register", returnUrl);
    }

    public static string GetSafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !returnUrl.StartsWith("/")
            || returnUrl.StartsWith("//")
            || returnUrl.Contains('\\')
            || returnUrl.Any(char.IsControl)
           )
        {
            return "/";
        }

        return returnUrl;
    }
    private static string BuildUrl(string page, string? returnUrl)
    {
        var safeReturnUrl = GetSafeReturnUrl(returnUrl);
        return $"{page}?returnUrl={Uri.EscapeDataString(safeReturnUrl)}";
    }
}
