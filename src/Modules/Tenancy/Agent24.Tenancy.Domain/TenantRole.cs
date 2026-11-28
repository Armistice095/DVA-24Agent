namespace Agent24.Tenancy.Domain;

/// <summary>Rôles disponibles au sein d'un tenant.</summary>
public enum TenantRole
{
    Owner = 0,
    Manager = 1,
    Operator = 2,
    Viewer = 3,
}
