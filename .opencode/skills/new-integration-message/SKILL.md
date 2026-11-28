---
name: new-integration-message
description: Publier ou consommer un message d'intégration entre modules de 24Agent via l'outbox, l'inbox et RabbitMQ (contrat, consommateur idempotent, enregistrement, test). À utiliser pour toute communication asynchrone entre modules ou tout événement à publier.
---

# Message d'intégration (outbox / inbox / RabbitMQ)

Garantie : publication au moins une fois, effet en base exactement une fois. L'ordre n'est pas garanti : un consommateur ne doit pas en dépendre.

## Checklist
1. **Contrat** : un `record` sealed dérivant de `IntegrationMessage`, annoté `[MessageName("module.nom-evenement.v1")]` (nom versionné, jamais réutilisé avec un autre sens). Placé dans `Contracts` du module émetteur (ou `Application` si le message reste interne au module). Aucune référence à RabbitMQ en dehors d'`Infrastructure.Core`.
2. **Publier** : `dbContext.Publish(new MonMessage(...))` puis `SaveChangesAsync` : le message est écrit dans l'outbox dans la **même transaction** que les données. Ne publie jamais directement sur le broker.
3. **Consommer** : un handler `IIntegrationMessageHandler<TMessage>` dans l'Infrastructure du module consommateur, enregistré avec `services.AddIntegrationConsumer<TMessage, THandler, TDbContext>("<module>.on-<evenement>")`. Le traitement est rendu idempotent par l'inbox, dans la transaction du `DbContext` du consommateur.
4. **Outbox du module émetteur** : `services.AddOutboxSource("<schema>")`, et `MessagingSchema.Script("<schema>")` dans la première migration du module.
5. **Échecs** : les messages épuisés vont dans `<consommateur>.dead-letter` ; ceux sans écouteur dans `agent24.unrouted`. Ne jamais avaler une exception pour « faire passer » un message.
6. **Tests** : calque-toi sur `tests/Agent24.Messaging.Tests` (outbox, inbox, livraison RabbitMQ). Teste le rejeu : le même message reçu deux fois ne produit qu'un effet.
7. Vérifie `dotnet build` (0 avertissement) et `dotnet test` (PostgreSQL et RabbitMQ requis).
