using Fleet.Domain.Auth;

namespace Fleet.Domain.Privacy;

public static class DeviceCodeMasker
{
    // DEV-7F3A-XC54 -> DEV-****-XC54
    public static string Mask(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "****";

        var parts = code.Split('-');

        // Formato inesperado: mejor ocultar de más que filtrar de menos
        if (parts.Length != 3)
            return "****";

        return $"{parts[0]}-{new string('*', 4)}-{parts[2]}";
    }

    // Admin ve el código real; cualquier otro rol lo ve enmascarado
    public static string ForRole(string code, UserRole role) =>
        role == UserRole.Admin ? code : Mask(code);
}