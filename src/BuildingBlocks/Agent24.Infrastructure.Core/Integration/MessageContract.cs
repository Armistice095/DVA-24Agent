using System.Reflection;
using System.Text.Json;
using Agent24.SharedKernel;

namespace Agent24.Infrastructure.Core.Integration;

/// <summary>Nom et format de sérialisation des messages : un seul endroit pour l'émetteur et le consommateur.</summary>
public static class MessageContract
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static string NameOf(Type messageType) =>
        messageType.GetCustomAttribute<MessageNameAttribute>(inherit: false)?.Name
        ?? throw new InvalidOperationException(
            $"Le message {messageType.Name} doit porter l'attribut [MessageName(\"module.nom.v1\")].");
}
