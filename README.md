# 24Agent

*24Agent by DVA Labs* : agent IA autonome qui gère la relation client des entreprises 24h/24.

Documentation du projet : dossier [`docs/`](docs/) (vision, architecture, PRD, plan, plan détaillé, journal).

## Prérequis

- SDK **.NET 10** (voir `global.json`)
- **Docker** et Docker Compose
- Git

## Démarrage

```bash
# 1. Infrastructure locale (PostgreSQL, Redis, RabbitMQ, Seq)
cd deploy/dev
cp .env.example .env
docker compose up -d
cd ../..

# 2. Compiler et tester (les tests d'intégration exigent PostgreSQL et RabbitMQ : étape 1)
dotnet restore
dotnet build
dotnet test

# 3. Créer les schémas des modules (« tenancy », « channels » ; rôle propriétaire, rejouable) et le tenant de démo
dotnet run --project src/Hosts/Agent24.Api -- db:migrate
$env:AGENT24_SEED_PASSWORD = "choisis-un-mot-de-passe"   # PowerShell ; bash : export AGENT24_SEED_PASSWORD=...
dotnet run --project src/Hosts/Agent24.Api -- db:seed    # Owner : owner@24agent.local

# 4. Lancer l'API
dotnet run --project src/Hosts/Agent24.Api
# puis ouvrir http://localhost:5080/health/ready ; POST /auth/login, GET /auth/me (avec le jeton)

# 5. Lancer le Worker (relais d'outbox et consommateurs)
dotnet run --project src/Hosts/Agent24.Worker
```

Configuration : en développement, les chaînes de connexion et la clé JWT sont dans `appsettings.Development.json`.
En production, les fournir par variables d'environnement (`ConnectionStrings__Agent24Db` avec le rôle `agent24_app`, `Jwt__Key` d'au moins 32 caractères) ; l'API refuse de démarrer sans clé valide.

Wuzapi (WhatsApp de développement, D-001) : l'adaptateur n'est enregistré que si `Wuzapi:Enabled` est vrai, ce qui n'est le cas que dans `appsettings.Development.json` (`Wuzapi:BaseUrl`, par défaut http://localhost:8080). Les secrets d'une connexion Wuzapi sont `userToken` (obligatoire) et `baseUrl` (facultatif). Côté Wuzapi : `WEBHOOK_FORMAT=json`, et soit une clé HMAC (`POST /session/hmac/config`, au moins 32 caractères, égale au secret de webhook de la connexion), soit un webhook déclaré avec `?secret=<secret de webhook>`.

Les secrets des tenants (jetons de canal, plus tard clés de paiement) sont chiffrés en AES-256-GCM avant d'être écrits en base. Les clés sont dans la section `SecretProtection` :
en développement, une clé de dev est dans `appsettings.Development.json` (Api et Worker, **la même**) ; en production, générer une clé par environnement (`openssl rand -base64 32`)
et la fournir par variables d'environnement, sans jamais la mettre dans le dépôt :

```bash
SecretProtection__ActiveKeyId=prod-1
SecretProtection__Keys__prod-1=<32 octets en base64>
```

Rotation : ajouter une seconde clé, la désigner comme `ActiveKeyId`, rechiffrer les valeurs (`ISecretProtector.RequiresRotation`), puis retirer l'ancienne. **Perdre la clé rend les secrets illisibles** : la sauvegarder hors du VPS.

Sur un volume PostgreSQL existant, créer les rôles restreints `agent24_app` et `agent24_relay` (la RLS ne protège pas un superutilisateur) ; le script est rejouable :

```bash
docker compose -f deploy/dev/docker-compose.yml exec -T postgres psql -U agent24 -d agent24 -f /docker-entrypoint-initdb.d/01-roles.sql
```

### Passage de RabbitMQ 3 à 4.4 (une seule fois)

Un volume créé par RabbitMQ 3.13 ne peut pas être ouvert directement par 4.4. En développement, on le supprime (les files locales sont perdues) :

```bash
docker compose -f deploy/dev/docker-compose.yml rm -sf rabbitmq
docker volume rm agent24-dev_rabbitmq-data
docker compose -f deploy/dev/docker-compose.yml up -d
```

| Service | URL |
|---|---|
| API | http://localhost:5080 |
| RabbitMQ (management) | http://localhost:15672 |
| Seq (logs) | http://localhost:5341 |

> Le stockage d'objets (médias, PDF) utilise **Cloudflare R2** (API S3), sans service local. Voir `deploy/dev/.env.example`.

## Développer dans le cloud (GitHub Codespaces)

Pour ne rien lancer de lourd sur un petit PC : le dossier `.devcontainer/` décrit un environnement complet (SDK .NET 10, PostgreSQL, Redis, RabbitMQ, Seq). VS Code s'ouvre dans le navigateur (ou en local, en ne servant que d'écran).

1. Pousser le dépôt sur GitHub, puis **Code > Codespaces > Create codespace on main** (choisir 2 cœurs / 8 Go minimum).
2. Attendre la fin de la création : `dotnet restore` et `db:migrate` sont lancés automatiquement.
3. Dans le terminal du Codespace, suivre les étapes 3 à 5 de « Démarrage » ci-dessus (seed, API, Worker, tests). Les commandes `dotnet` sont identiques ; l'étape 1 (docker compose) est déjà faite par le devcontainer.
4. L'onglet **Ports** donne les URL : API (5080), RabbitMQ (15672), Seq (80). Un port est privé par défaut ; pour recevoir un webhook (Wuzapi, WhatsApp Cloud API), passer le port 5080 en **Public** le temps du test, puis le remettre en privé.

Les services sont joints par nom (`postgres`, `rabbitmq`, `seq`) via des variables d'environnement définies dans `.devcontainer/docker-compose.devcontainer.yml` ; `appsettings.Development.json` reste inchangé et continue de fonctionner en local.
Un Codespace arrêté ne coûte que le stockage ; il s'éteint seul après 30 minutes d'inactivité (réglable dans les paramètres GitHub). Les données PostgreSQL survivent à l'arrêt, pas à la suppression du Codespace.

## Structure

```
src/
  BuildingBlocks/   SharedKernel, Application.Abstractions, Infrastructure.Core
  Modules/          Tenancy, Channels, Conversations, Agent, Catalog, Orders, Payments
                    (chacun : Domain, Application, Infrastructure, Contracts)
  Hosts/            Api, Worker, Scheduler, CompositionRoot
tests/              Architecture.Tests, Infrastructure.Core.Tests, Multitenancy.Tests et Messaging.Tests (intégration)
deploy/dev/         docker-compose de développement
tools/              progress.py (tableau de bord du plan détaillé)
docs/               documentation du projet
```

## Règles d'architecture (vérifiées par les tests)

- `Domain` ne dépend ni d'`Application` ni d'`Infrastructure`.
- Un module ne référence jamais le `Domain`, l'`Application` ni l'`Infrastructure` d'un autre module : seul `Contracts` est partageable.
- Voir `docs/01-architecture.md` §5.

## Messagerie (outbox, inbox, RabbitMQ)

Garantie : publication **au moins une fois**, effet en base **exactement une fois**. L'ordre des messages n'est pas garanti.

Pour ajouter un module qui publie ou consomme :

```csharp
// 1. Contracts (ou Application pour un message interne au module)
[MessageName("orders.order-confirmed.v1")]
public sealed record OrderConfirmed(Guid OrderId) : IntegrationMessage;

// 2. Infrastructure : le DbContext hérite de ModuleDbContext (Schema => "orders")
services.AddDbContext<OrdersDbContext>((sp, options) => options.UseNpgsql(cs).AddTenantInterceptors(sp));
services.AddOutboxSource("orders");
services.AddIntegrationConsumer<OrderConfirmed, OrderConfirmedHandler, PaymentsDbContext>("payments.on-order-confirmed");

// 3. Première migration du module
migrationBuilder.Sql(MessagingSchema.Script("orders"));

// 4. Publier : enregistré dans la même transaction que les données
dbContext.Publish(new OrderConfirmed(order.Id));
await dbContext.SaveChangesAsync(ct);
```

Les messages épuisés vont dans `<consommateur>.dead-letter` ; ceux que personne n'écoute dans `agent24.unrouted` (conservés 14 jours). Les deux se consultent dans l'interface RabbitMQ.

## Suivi du projet

- État d'avancement : `docs/04-plan-detaille.md` (recalculer avec `python3 tools/progress.py`).
- Historique des faits et décisions : `docs/JOURNAL.md`.

## Observabilité

| Besoin | Où regarder |
|---|---|
| Logs structurés (tous les hôtes) | Seq : http://localhost:5341 ; filtrer par `TenantId`, `CorrelationId`, `Service` (`agent24-api`, `agent24-worker`, `agent24-scheduler`) |
| Traces (requête HTTP → SQL → message → consommateur) | Seq, menu **Traces** ; la trace d'une requête porte le même identifiant que le `CorrelationId` des logs |
| Retrouver une requête depuis un retour client | L'API renvoie l'en-tête `X-Correlation-Id` : le coller dans Seq (`CorrelationId = '...'`) |
| API vivante / prête | `GET /health/live` (le processus répond), `GET /health/ready` (PostgreSQL répond ; 503 sinon, JSON sans détail d'erreur) |
| Worker et Scheduler (pas de HTTP) | Leur état de santé (PostgreSQL, RabbitMQ) est écrit dans les logs toutes les 30 s : chercher « Vérification de santé en échec » |

Configuration (section `Observability`) : `SeqUrl`, `SeqApiKey`, `OtlpTracesEndpoint`, `TraceSampleRatio`. En développement, elles sont dans `appsettings.Development.json` ;
en production, les fournir par variables d'environnement (`Observability__SeqUrl`, `Observability__SeqApiKey`, ...). Sans URL, les logs restent dans la console et aucune trace n'est exportée.
Les métriques et un export de production (Grafana, Tempo...) viennent plus tard (S-21).
