namespace CorePulse.Diagnostics;

public static class ExceptionSanitizer
{
    public static string ToSafeReason(Exception ex) =>
        ex.GetType().Name;

    public static string ToSafeLastError(Exception ex)
    {
        var typeName = ex.GetType().Name;
        var message = ex.Message ?? string.Empty;
        var hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(message)))[..8];
        return $"{typeName}:{hash}";
    }
}
