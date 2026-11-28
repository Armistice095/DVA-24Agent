---
name: new-tenant-entity
description: Ajouter une entité ou un agrégat appartenant à un tenant dans un module de 24Agent (Domain, EF Core, migration avec RLS PostgreSQL, test d'isolation). À utiliser pour toute nouvelle table portant des données d'un tenant.
---

# Nouvelle entité rattachée à un tenant

Le multi-tenant a deux barrières : le filtre global EF Core **et** la Row-Level Security PostgreSQL. Les deux sont obligatoires.

## Checklist
1. **Domain** : l'agrégat hérite de `TenantAggregateRoot<TId>` (ou `TenantEntity<TId>` pour une entité non racine), définis dans `Agent24.SharedKernel`. Ne renseigne jamais `TenantId` à la main : l'intercepteur de sauvegarde l'assigne puis le verrouille. Constructeur privé sans paramètre réservé à l'ORM.
2. **Infrastructure du module** : le `DbContext` du module hérite de `ModuleDbContext` (qui porte le filtre de tenant et l'outbox) et expose son schéma PostgreSQL (`Schema`, ex. `orders`). Ajoute le `DbSet` et la configuration EF (clé, longueurs, index ; index unique pour toute clé d'idempotence comme l'identifiant externe d'un message).
3. **Enregistrement** : dans le module (`<Module>Module.cs`), `AddDbContext` avec `AddTenantInterceptors(sp)` comme dans le README, section « Messagerie ».
4. **Migration** : la première migration du module appelle `MessagingSchema.Script("<schema>")` (tables outbox/inbox). Pour **chaque** table de tenant, ajoute `migrationBuilder.Sql(TenantRowLevelSecurity.Script("<schema>", "<table>"))`. Les migrations s'exécutent avec le rôle propriétaire ; l'application se connecte avec le rôle restreint `agent24_app` (`deploy/dev/initdb/01-roles.sql`).
5. **Test d'isolation** : calque-toi sur `tests/Agent24.Multitenancy.Tests/TenantIsolationTests.cs` : le tenant A ne lit ni n'écrit ce du tenant B, y compris en contournant le filtre EF (SQL brut). Se connecter en superutilisateur rendrait le test faux.
6. **Architecture** : aucun autre module ne référence ce Domain. Pour exposer des données ailleurs, passe par une interface ou un message dans `Contracts`.

## Pièges
- La RLS ne protège pas un superutilisateur ni un rôle `BYPASSRLS`.
- Ne lis jamais les tables d'un autre module.
- Lance `dotnet test` : les tests d'architecture doivent rester verts.
