using System.Text.RegularExpressions;

namespace FacturPro.Api.Services;

public class PasswordService
{
    private const int WorkFactor = 11;

    public bool EsHashBcrypt(string? valor) =>
        !string.IsNullOrEmpty(valor) &&
        valor.Length >= 59 &&
        (valor.StartsWith("$2a$", StringComparison.Ordinal) ||
         valor.StartsWith("$2b$", StringComparison.Ordinal) ||
         valor.StartsWith("$2y$", StringComparison.Ordinal));

    public string Hashear(string passwordPlano)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordPlano);
        return BCrypt.Net.BCrypt.HashPassword(passwordPlano, WorkFactor);
    }

    public bool VerificarYMigrar(string? passwordPlano, string? hashAlmacenado, out string? nuevoHashMigrado)
    {
        nuevoHashMigrado = null;
        if (string.IsNullOrEmpty(passwordPlano) || string.IsNullOrEmpty(hashAlmacenado))
            return false;

        if (EsHashBcrypt(hashAlmacenado))
            return BCrypt.Net.BCrypt.Verify(passwordPlano, hashAlmacenado);

        // Migración transparente para cuentas semilla que aún tengan contraseña en texto plano
        if (hashAlmacenado == passwordPlano)
        {
            nuevoHashMigrado = Hashear(passwordPlano);
            return true;
        }

        return false;
    }

    public bool ValidarFortaleza(string? password, out string mensajeError)
    {
        mensajeError = "";
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        {
            mensajeError = "La contraseña debe tener al menos 8 caracteres.";
            return false;
        }

        if (!Regex.IsMatch(password, "[A-ZÁÉÍÓÚÑ]"))
        {
            mensajeError = "La contraseña debe incluir al menos una letra mayúscula.";
            return false;
        }

        if (!Regex.IsMatch(password, "[a-záéíóúñ]"))
        {
            mensajeError = "La contraseña debe incluir al menos una letra minúscula.";
            return false;
        }

        if (!Regex.IsMatch(password, @"\d"))
        {
            mensajeError = "La contraseña debe incluir al menos un número.";
            return false;
        }

        if (!Regex.IsMatch(password, @"[^A-Za-z0-9ÁÉÍÓÚáéíóúÑñ\s]"))
        {
            mensajeError = "La contraseña debe incluir al menos un carácter especial (ej. *, #, @, !).";
            return false;
        }

        return true;
    }
}
