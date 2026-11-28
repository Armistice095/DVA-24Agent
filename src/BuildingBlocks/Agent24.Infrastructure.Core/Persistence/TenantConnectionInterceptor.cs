using System.Data.Common;
using Agent24.Application.Abstractions.Tenancy;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Agent24.Infrastructure.Core.Persistence;

/// <summary>
/// Deuxième barrière d'isolation : à chaque ouverture de connexion, communique le tenant courant à PostgreSQL
/// (paramètre de session « app.tenant_id »), que les politiques Row-Level Security utilisent.
/// La valeur est réécrite à CHAQUE ouverture, y compris vide : une connexion rendue au pool ne garde jamais
/// le tenant de son utilisateur précédent.
/// </summary>
public sealed class TenantConnectionInterceptor(ITenantContext tenantContext) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = $"SELECT set_config('{TenantRowLevelSecurity.SettingName}', @tenant, false)";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = tenantContext.TenantId?.ToString() ?? string.Empty;
        command.Parameters.Add(parameter);

        return command;
    }
}
