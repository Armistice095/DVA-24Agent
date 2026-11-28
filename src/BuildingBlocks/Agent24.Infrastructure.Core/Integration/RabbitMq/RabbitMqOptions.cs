using RabbitMQ.Client;

namespace Agent24.Infrastructure.Core.Integration.RabbitMq;

/// <summary>Connexion et réglages RabbitMQ (4.3 minimum, pour la relance différée des files quorum).</summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>Préfixe des échanges et files (vide en temps normal, unique pendant les tests).</summary>
    public string NamePrefix { get; set; } = string.Empty;

    /// <summary>Messages non acquittés réservés par consommateur.</summary>
    public ushort PrefetchCount { get; set; } = 16;

    /// <summary>Messages traités en parallèle par consommateur.</summary>
    public ushort ConsumerConcurrency { get; set; } = 4;

    /// <summary>Nombre de nouvelles tentatives avant la dead-letter. Argument de file : voir RabbitMqTopology.</summary>
    public int DeliveryLimit { get; set; } = 5;

    /// <summary>La relance est différée de : minimum × nombre d'échecs, plafonné au maximum.</summary>
    public TimeSpan RetryMinDelay { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(1);

    public TimeSpan PublishTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Temps laissé aux traitements en cours à l'arrêt (inférieur au délai d'arrêt de l'hôte, 30 s).</summary>
    public TimeSpan DrainTimeout { get; set; } = TimeSpan.FromSeconds(20);

    internal ConnectionFactory CreateConnectionFactory(string clientName)
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            throw new InvalidOperationException("RabbitMq:Username et RabbitMq:Password sont obligatoires.");
        }

        return new ConnectionFactory
        {
            HostName = Host,
            Port = Port,
            VirtualHost = VirtualHost,
            UserName = Username,
            Password = Password,
            ClientProvidedName = clientName,
            // La reconnexion est gérée par notre code (un seul mécanisme, prévisible).
            AutomaticRecoveryEnabled = false,
        };
    }
}
