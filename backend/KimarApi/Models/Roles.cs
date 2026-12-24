namespace KimarApi.Models;

// Roles del sistema. Son constantes (no enum) porque [Authorize(Roles = ...)] exige strings constantes
// y porque Usuario.Rol se persiste como texto libre.
public static class Roles
{
    public const string Admin = "admin";
    public const string Gestor = "gestor";
    public const string Vendedor = "vendedor";
    public const string Encargado = "encargado";
    public const string Deposito = "deposito";
    public const string Repartidor = "repartidor";

    public static readonly string[] Todos = [Admin, Gestor, Vendedor, Encargado, Deposito, Repartidor];

    // Combinaciones para atributos [Authorize(Roles = ...)]
    public const string Gestion = "admin,gestor";
    public const string GestionYDeposito = "admin,gestor,deposito";
    public const string AnularVenta = Gestion + "," + Encargado;
    public const string AltaVenta = Gestion + "," + Encargado;
    public const string Comercial = "admin,gestor,vendedor,encargado";
    public const string GestionYReparto = "admin,gestor,repartidor";
    public const string Preparacion = "admin,gestor,deposito,encargado";
    public const string Entregas = "admin,gestor,repartidor,encargado";

    public static bool EsValido(string? rol) => rol is not null && Todos.Contains(rol);
}
