# 24Agent : Architecture technique

*24Agent by DVA Labs* · Version 0.5 · 27 novembre 2026 · Statut : décisions ADR arbitrées, à relire

> **Changements de la v0.5** : MassTransit remplacé par `RabbitMQ.Client` et du code maison (ADR-022, §7.3).
>
> **Changements de la v0.4** : Blazor Server (ADR-010) et FedaPay (ADR-018) retenus.
>
> **Changements de la v0.3** : paiement via un agrégateur au MVP (§10, ADR-018) ; unité de quota tranchée : la conversation (§8.9, ADR-019).
>
> **Changements de la v0.2** : mode `Waiting` où l'agent continue de répondre (§7.4), simulation de frappe (§8.7), routage de modèles Haiku/Sonnet (§8.8), quotas, paliers et recharges (§8.9), rétention des données (§12.1), notes vocales reportées en V2, produit générique sans client pilote, réponse du responsable uniquement via la console, ADR 004, 009, 010, 011 et 012 tranchées.

---

## 1. Objet et périmètre

Ce document décrit l'architecture cible de 24Agent : un SaaS B2B multi-tenant dans lequel un agent IA autonome gère la relation client d'une entreprise sur plusieurs canaux de messagerie (réponses, commandes, paiements, rendez-vous, escalade vers un humain, marketing).

Il couvre : les principes directeurs, la stack, la structure de la solution, le modèle de domaine, le flux d'un message de bout en bout, le moteur d'agent, le multi-tenant, la sécurité, les paiements, l'observabilité et les décisions d'architecture (ADR).

Il ne couvre pas : le PRD (besoins produit détaillés) et le PLAN (découpage et planning), qui feront l'objet de documents séparés (`02-prd.md`, `03-plan.md`).

### Périmètre du MVP

| Inclus dans le MVP | Reporté (V2+) |
|---|---|
| Canal WhatsApp (Wuzapi en dev, Cloud API en prod) | Messenger, e-mail, TikTok |
| Réponses fondées sur le catalogue du tenant | Prise de rendez-vous (module Scheduling) |
| Création de commande, devis, facture | Marketing généré (images, vidéo) |
| Lien de paiement via un agrégateur (mobile money) | Connexion directe MTN MoMo, Stripe, PayPal |
| Escalade, mode d'attente et reprise en main humaine | Analytique avancée, A/B des prompts |
| Console de supervision minimale (web, Blazor) | Applications mobile et desktop |
| Produit générique, validé sur un tenant de démo interne | Facturation automatique des abonnements |
| Suivi d'usage, quotas par palier, alertes | Achat de recharges (top-up) en libre-service |
| Notes vocales reçues et stockées, non transcrites | Compréhension des notes vocales, langues locales parlées |

---

## 2. Principes directeurs

1. **Le LLM propose, le code décide.** Le modèle ne détient aucune vérité métier. Prix, stocks, disponibilités, montants et statuts viennent toujours de la base. Toute action passe par un *tool* typé, validé côté serveur.
2. **Webhook rapide, traitement asynchrone.** Un webhook entrant répond en moins d'une seconde. Tout le reste passe par une file.
3. **Idempotence partout.** Les fournisseurs rejouent leurs webhooks. Un message, un paiement ou une commande ne doit jamais être traité deux fois.
4. **Une conversation = un seul traitement actif à la fois.** Sinon l'agent répond trois fois à trois messages rapprochés, avec des réponses contradictoires.
5. **Isolation des tenants par défaut.** Un oubli de filtre ne doit jamais exposer les données d'un autre tenant : deux barrières (applicative et base de données).
6. **Monolithe modulaire d'abord.** Des frontières nettes entre modules, un seul déploiement. On extrait un service seulement quand une charge ou une équipe le justifie.
7. **Tout fournisseur externe est derrière une abstraction** : canaux, LLM, paiements, stockage. Wuzapi → Cloud API, Claude → GPT, agrégateur → MTN MoMo direct ou Stripe se changent sans toucher au domaine.
8. **Observable dès le premier jour** : traces, logs structurés, métriques, et coût LLM par tenant.
9. **L'humain garde la main, sans jamais laisser le client dans le vide.** Statut de conversation explicite et bouton de reprise. L'agent ne se tait que lorsqu'un humain a réellement pris la conversation ; tant que personne ne l'a prise, il continue de répondre, en mode restreint (§7.4).
10. **Un produit générique, pas un projet sur mesure.** Aucune logique, aucun prompt ni aucune donnée propre à un client en dur dans le code : tout est configuration du tenant. Le produit est validé sur un tenant de démo interne (jeu de données fictif), pas sur un client pilote.

---

## 3. Stack technique

| Domaine | Choix | Remarque |
|---|---|---|
| Runtime | .NET 10, C# | LTS |
| API | ASP.NET Core (Minimal APIs + endpoints groupés) | Webhooks, API console |
| ORM | EF Core + Npgsql | Dapper ponctuel pour les lectures lourdes |
| Base de données | PostgreSQL 16+ | Row-Level Security, JSONB, `pgvector` plus tard |
| Cache / verrous | Redis | Verrous de conversation, rate limiting, cache catalogue |
| Messaging | RabbitMQ 4.4 (4.3 minimum) via `RabbitMQ.Client`, outbox et inbox maison | Décidé (ADR-022). Changer de broker imposerait de réécrire le transport |
| Jobs planifiés | Hangfire ou Quartz.NET | Relances, réconciliation, expirations, purge de rétention |
| Temps réel | SignalR | Console de supervision |
| Résilience | Polly (via `Microsoft.Extensions.Http.Resilience`) | Retry, circuit breaker, timeouts |
| Observabilité | OpenTelemetry (traces) + Serilog + Seq (dev) | Livré en M0.7.1 : logs et traces dans Seq. Export OTLP vers Grafana ou équivalent en prod (S-21) |
| Stockage fichiers | **Cloudflare R2** via l'API S3 (ADR-020) | Médias reçus, images produits, factures PDF ; un bucket par environnement |
| Auth console | ASP.NET Core Identity + JWT | Décidé (ADR-009) |
| Frontend console | Blazor Server | Décidé (ADR-010) |
| Médiateur CQRS | Implémentation maison | Décidé (ADR-004), sans dépendance externe |
| LLM | Claude (Haiku et Sonnet, avec routage) | Décidé (ADR-011), voir §8.8 |
| Tests | xUnit, NetArchTest ; tests d'intégration contre les services du docker-compose (ADR-021) | FluentAssertions à ajouter si utile |
| Conteneurs | Docker (Compose en dev et sur le VPS) | |
| Hébergement | VPS Linux, reverse proxy avec TLS | Décidé (ADR-012) |

---

## 4. Vue d'ensemble

### 4.1 Diagramme de contexte

```mermaid
flowchart LR
    Client([Client final]) -->|message| Canal[WhatsApp / Messenger / E-mail]
    Canal -->|webhook| GW[24Agent API]
    GW --> Q[(File de messages)]
    Q --> W[Workers]
    W --> LLM[Fournisseur LLM]
    W --> PAY[Agrégateur de paiement]
    W -->|réponse| Canal
    Resp([Responsable / Opérateur]) <-->|SignalR + API| GW
    GW <--> DB[(PostgreSQL)]
    W <--> DB
    W <--> R[(Redis)]
```

### 4.2 Processus déployables

Un même code, trois points d'entrée (rôles) déployables séparément dès que nécessaire :

| Processus | Rôle |
|---|---|
| `Api` | Webhooks entrants, API de la console, SignalR |
| `Worker` | Consommateurs de messages : pipeline entrant, moteur d'agent, envoi sortant, paiements |
| `Scheduler` | Tâches planifiées (peut être hébergé dans `Worker` au début) |

---

## 5. Structure de la solution

### 5.1 Arborescence

```
24Agent/
├── docs/
├── src/
│   ├── BuildingBlocks/
│   │   ├── Agent24.SharedKernel/            # Entity, AggregateRoot, ValueObject, IDomainEvent, Result
│   │   ├── Agent24.Application.Abstractions/# ICommand, IQuery, behaviors, ITenantContext
│   │   └── Agent24.Infrastructure.Core/     # Outbox, inbox, EF base, multi-tenant, sécurité
│   ├── Modules/
│   │   ├── Tenancy/                         # Tenants, utilisateurs, abonnements, quotas
│   │   ├── Channels/                        # Connexions de canaux, adaptateurs, webhooks
│   │   ├── Conversations/                   # Conversations, messages, handoff
│   │   ├── Agent/                           # Orchestrateur, tools, prompts, ILlmClient
│   │   ├── Catalog/                         # Produits, prix, stock, médias
│   │   ├── Orders/                          # Commandes, devis, factures
│   │   ├── Payments/                        # Paiements, fournisseurs, réconciliation
│   │   └── Scheduling/                      # (V2) Calendriers, créneaux, rendez-vous
│   └── Hosts/
│       ├── Agent24.Api/
│       ├── Agent24.Worker/
│       └── Agent24.Scheduler/
├── tests/
│   ├── Architecture.Tests/                  # NetArchTest : règles de dépendance
│   ├── <Module>.UnitTests/
│   └── <Module>.IntegrationTests/           # contre les services du docker-compose (PostgreSQL, RabbitMQ, Redis)
├── deploy/                                  # docker-compose, Dockerfiles, IaC
└── Agent24.sln
```

### 5.2 Structure interne d'un module

Chaque module suit la Clean Architecture en quatre projets :

```
Modules/Orders/
├── Agent24.Orders.Domain/          # Agrégats, value objects, événements de domaine, règles
├── Agent24.Orders.Application/     # Commandes, requêtes, handlers, ports (interfaces)
├── Agent24.Orders.Infrastructure/  # EF Core (DbContext du module), repositories, adaptateurs
└── Agent24.Orders.Contracts/       # Événements d'intégration et interfaces publiques (seule surface visible des autres modules)
```

### 5.3 Règles de dépendance (vérifiées par `NetArchTest`)

- `Domain` ne dépend de rien, hors `SharedKernel`.
- `Application` dépend de `Domain` et de `Abstractions`.
- `Infrastructure` dépend de `Application` et `Domain`.
- Un module ne référence **jamais** le `Domain`, l'`Application` ni l'`Infrastructure` d'un autre module. Seul `Contracts` est partageable.
- Un module ne lit **jamais** les tables d'un autre module. Il passe par une interface de `Contracts` (appel synchrone en processus) ou par un événement d'intégration (asynchrone).
- Chaque module possède son `DbContext` et son schéma PostgreSQL (`orders.*`, `conversations.*`, etc.). Cela prépare une extraction future.

### 5.4 Choix applicatifs

- **CQRS léger** : commandes et requêtes séparées, avec un dispatcher maison (ADR-004) : résolution des handlers par injection de dépendances, pipeline de behaviors, aucune bibliothèque externe.
- **Pipeline behaviors** : validation (FluentValidation), journalisation, transaction, résolution du tenant, mesure de performance.
- **Result pattern** pour les erreurs métier prévisibles ; exceptions réservées à l'anormal.
- **Pas de repository générique** : un repository par agrégat, avec les seules méthodes utiles.

---

## 6. Modèle de domaine

### 6.1 Cartographie des contextes

```mermaid
flowchart TB
    Tenancy --> Channels
    Tenancy --> Catalog
    Channels -->|MessageReceived| Conversations
    Conversations -->|ConversationNeedsReply| Agent
    Agent -->|tools| Catalog
    Agent -->|tools| Orders
    Agent -->|tools| Payments
    Agent -->|tools| Scheduling
    Agent -->|SendMessage| Conversations
    Conversations -->|OutboundMessageQueued| Channels
    Orders -->|OrderConfirmed| Payments
    Payments -->|PaymentSucceeded| Orders
    Orders -->|OrderPaid| Conversations
```

### 6.2 Agrégats par module

**Tenancy**
- `Tenant` (racine) : nom, secteur, fuseau horaire, langue par défaut, devise, statut, plan, quotas, `AgentProfile` (ton, consignes, règles métier, horaires, politique d'escalade).
- `TenantUser` : utilisateur de la console, rôle (`Owner`, `Manager`, `Operator`, `Viewer`).
- `Subscription` : palier (Starter, Pro…), quotas mensuels, période de facturation, état.
- `UsageRecord` : consommation (tokens par modèle, conversations comptabilisées), agrégée par période.
- `QuotaTopUp` : recharge achetée (volume, validité, statut).

**Channels**
- `ChannelConnection` (racine) : tenant, type (`WhatsAppWuzapi`, `WhatsAppCloud`, `Messenger`, `Email`), identifiant externe, état de session, secrets chiffrés, secret de webhook.
- `InboundWebhookLog` : payload brut, signature, horodatage, statut de traitement (audit et rejeu).

**Conversations**
- `Contact` (racine) : tenant, identité par canal (`ChannelIdentity` = canal + identifiant externe), nom, langue, tags, notes, consentement marketing, préférences.
- `Conversation` (racine) : contact, connexion de canal, `ConversationMode` (`Agent`, `Waiting`, `Human`, `Closed`), motif et horodatage de l'escalade, horodatage de prise en charge, utilisateur assigné, dossier de transfert (résumé et informations recueillies), dernier message, fenêtre de réponse (ex. 24 h WhatsApp), résumé glissant, version (concurrence optimiste).
- `Message` (entité de `Conversation` ou table dédiée pour le volume) : direction, auteur (`Customer`, `Agent`, `Human`, `System`), contenu typé (texte, image, audio, document, template), identifiant externe, état de livraison (`Queued`, `Sent`, `Delivered`, `Read`, `Failed`).

**Catalog**
- `Product` (racine) : SKU, nom, description, variantes, prix, devise, stock, attributs, statut.
- `ProductMedia` : images et vidéos de référence (utiles pour le marketing en V2).
- `KnowledgeEntry` : FAQ, politiques (livraison, retours, horaires), document de connaissance.

**Orders**
- `Order` (racine) : contact, lignes (`OrderLine`), adresse de livraison, totaux, statut (`Draft`, `Quoted`, `Confirmed`, `AwaitingPayment`, `Paid`, `Fulfilled`, `Cancelled`), origine (conversation).
- `Quote`, `Invoice` : documents générés (numérotation par tenant, PDF stocké).

**Payments**
- `PaymentRequest` (racine) : commande, montant, devise, fournisseur, référence externe, lien, statut (`Created`, `Pending`, `Succeeded`, `Failed`, `Expired`, `Refunded`), expiration.
- `PaymentProviderAccount` : configuration chiffrée du fournisseur par tenant.
- `PaymentEvent` : callbacks bruts reçus (audit et réconciliation).

**Agent**
- `AgentRun` (racine) : conversation, déclencheur, modèle, statut, durée, tokens entrée/sortie, coût estimé, étapes (`AgentStep` : appel LLM, appel de tool, résultat).
- `PromptTemplate` : prompts système versionnés (global, modèle d'activité optionnel, tenant).

**Scheduling (V2)**
- `Calendar`, `AvailabilityRule`, `Appointment`.

### 6.3 Événements

| Type | Exemples | Transport |
|---|---|---|
| Événement de domaine | `OrderConfirmed`, `ConversationHandedOff` | En processus, dans la même transaction |
| Événement d'intégration | `MessageReceived`, `PaymentSucceeded`, `OrderPaid` | Outbox → RabbitMQ → inbox du consommateur |

Règle : un événement de domaine est converti en événement d'intégration par un handler, jamais exposé tel quel hors du module.

---

## 7. Flux d'un message de bout en bout

### 7.1 Message entrant

```mermaid
sequenceDiagram
    participant C as Client
    participant P as Fournisseur de canal
    participant A as Api (webhook)
    participant Q as File
    participant W as Worker
    participant L as Agent / LLM
    participant D as PostgreSQL

    C->>P: Message
    P->>A: POST /webhooks/{provider}/{connectionId}
    A->>A: Vérifier signature, résoudre tenant
    A->>D: Enregistrer InboundWebhookLog (brut)
    A->>Q: Publier ProcessInboundWebhook
    A-->>P: 200 OK (< 1 s)
    Q->>W: ProcessInboundWebhook
    W->>W: Normaliser, dédupliquer (ID externe)
    W->>D: Contact + Conversation + Message (+ outbox)
    W->>Q: ConversationNeedsReply
    Q->>W: Traitement par conversation (verrou)
    alt Mode = Agent ou Waiting (outils restreints)
        W->>P: Accusé de lecture + « en train d'écrire »
        W->>L: Construire contexte, boucle LLM + tools
        L->>D: Tools : catalogue, commande, paiement
        L-->>W: Réponse
        W->>Q: SendOutboundMessage
        Q->>W: Envoi via adaptateur de canal
        W->>P: Message sortant
        P->>C: Réponse
    else Mode = Human (prise en charge effective)
        W->>D: Notifier la console (SignalR)
    end
```

### 7.2 Détail des étapes critiques

1. **Réception** : vérification de signature (HMAC pour Meta, secret ou token pour Wuzapi), résolution de la `ChannelConnection` à partir de l'URL, persistance du brut, publication, réponse `200`. Aucune logique métier ici.
2. **Normalisation** : chaque adaptateur de canal traduit le payload en un `InboundMessage` canonique (type, contenu, expéditeur, ID externe, horodatage, média éventuel).
3. **Déduplication** : contrainte unique `(tenant_id, channel_connection_id, external_message_id)`. Un doublon est ignoré silencieusement.
4. **Sérialisation par conversation** : verrou Redis par `conversation_id` (avec expiration), ou partitionnement des messages RabbitMQ par clé de conversation. Les messages rapprochés sont **regroupés** (fenêtre de debounce de 2 à 4 s) pour produire une seule réponse cohérente.
5. **Garde de mode** : seul le mode `Human` (un humain a réellement pris la conversation) réduit l'agent au silence ; la console est notifiée. En `Agent` et en `Waiting`, l'agent répond, avec des outils restreints en `Waiting` (§7.4).
6. **Exécution de l'agent** (section 8) avec simulation de frappe (§8.7), puis envoi sortant via la file, avec statut de livraison mis à jour par les accusés du fournisseur.
7. **Contrôle de fenêtre** : sur WhatsApp Cloud API, hors fenêtre de 24 h, seul un *template* approuvé peut être envoyé. Le module Channels refuse l'envoi libre et renvoie une erreur métier que l'agent sait gérer.

### 7.3 Garanties

- **Outbox transactionnelle** : l'état en base et la publication de l'événement sont atomiques. Un relais publie les événements de l'outbox vers le broker.
- **Inbox / idempotence consommateur** : chaque consommateur mémorise les ID de messages traités.
- **Livraison au moins une fois**, **effet exactement une fois** par idempotence.
- **Dead-letter queue** avec alerte et outil de rejeu depuis la console d'administration.

**Mise en œuvre (ADR-022)**

| Élément | Choix |
|---|---|
| Outbox | Table `outbox_messages` par schéma de module, écrite par `ModuleDbContext.Publish` dans la transaction métier. Hors migrations EF : créée par `MessagingSchema.Script` |
| Droits | `agent24_app` : insertion et lecture de son seul tenant (RLS). `agent24_relay` : tous les tenants, uniquement sur outbox et inbox |
| Relais | Dans le Worker ; `FOR UPDATE SKIP LOCKED` (plusieurs instances possibles) ; ligne marquée après confirmation du broker ; échec : délai croissant, jamais d'abandon |
| Topologie | Échange topic `agent24.events` ; une file quorum par consommateur ; échange alternatif `agent24.unrouted` ; déclarée par le relais et par les consommateurs |
| Relances | Relance différée native des files quorum (`basic.reject`), puis dead-letter « at-least-once » après la limite |
| Inbox | Clé (consommateur, message) insérée en premier, dans la transaction du handler |
| Contexte | Tenant en en-tête, restauré avant tout accès à la base ; corrélation et trace propagées |
| Limites | Pas de garantie d'ordre (la sérialisation par conversation, M1.4, reste nécessaire) ; les effets hors base d'un handler doivent être idempotents par eux-mêmes |

Interrogation du relais toutes les 500 ms : chaque passage par la file ajoute jusqu'à ce délai. À surveiller pour le budget de latence de M1 (`LISTEN/NOTIFY` si nécessaire).

### 7.4 Modes de conversation et passage à l'humain

Principe : **le silence de l'agent est la conséquence de la prise en charge humaine, jamais de l'escalade seule.** Le délai entre « le client demande un humain » et « un humain est là » est précisément le moment où le client a le plus besoin d'une réponse.

| Mode | Qui répond | Entrée | Sortie |
|---|---|---|---|
| `Agent` | L'agent, outils complets | Par défaut, ou « Rendre à l'agent » | Escalade (`escalate_to_human` ou règle automatique) |
| `Waiting` | L'agent, **en mode restreint** | Escalade demandée par le client, par l'agent ou par une règle | Un humain prend la main → `Human` ; ou l'humain rend à l'agent |
| `Human` | L'humain seul ; l'agent est silencieux | « Prendre la main », ou envoi d'un message depuis la console | « Rendre à l'agent », clôture, ou inactivité humaine (optionnelle) |
| `Closed` | Personne | Clôture manuelle ou inactivité | Un nouveau message du client rouvre la conversation en `Agent` |

**Comportement de l'agent en `Waiting`**

1. À l'escalade, un message unique prévient le client : le responsable est prévenu et prendra le relais, avec le délai réaliste selon les horaires du tenant.
2. Si le client réécrit pendant l'attente, l'agent continue : il accuse réception, répond aux questions simples (catalogue, FAQ, horaires, statut de commande) et **recueille les informations utiles** (besoin, produit, adresse, contraintes) pour les verser au dossier de transfert. Il ne répète pas mécaniquement « un responsable va vous répondre » à chaque message.
3. Outils restreints par défaut. Autorisés : lecture (`search_catalog`, `get_knowledge`, `get_customer_profile`, `check_order_status`) et `escalate_to_human` (pour enrichir le dossier). Désactivés : `confirm_order`, `create_payment_link`, remises, remboursements. Une politique par tenant et par motif d'escalade permet d'assouplir (par exemple un client qui voulait « parler au responsable » mais souhaite aussi commander un produit standard).
4. L'agent ne tranche jamais le sujet qui a motivé l'escalade (litige, remboursement, colère). Si on l'interroge, il explique que c'est le responsable qui décidera.
5. Le **dossier de transfert** (résumé et points ouverts) est mis à jour à chaque message client pendant l'attente, pour que l'humain reprenne sans relire toute la conversation.

**Côté entreprise**

- Si personne n'a pris la main après X minutes (configurable), nouvelle notification (console, e-mail, push), puis escalade vers un second responsable si configuré.
- Métrique suivie : **délai de prise en charge** (escalade → `Human`) par tenant, avec alerte au-dessus d'un seuil.

**Concurrence** : les transitions de mode sont protégées par la version de `Conversation` (concurrence optimiste). La garde de mode est réévaluée **juste avant l'envoi** du message sortant : si un humain a pris la main pendant que l'agent rédigeait, la réponse n'est pas envoyée ; elle est conservée comme brouillon visible de l'humain.

---

## 8. Moteur d'agent

### 8.1 Abstractions

```csharp
public interface ILlmClient
{
    Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken ct);
}

public interface IAgentTool
{
    string Name { get; }
    string Description { get; }
    JsonSchema InputSchema { get; }
    Task<ToolResult> ExecuteAsync(ToolContext context, JsonElement input, CancellationToken ct);
}
```

- `ILlmClient` a une implémentation par fournisseur (Anthropic, OpenAI). Le choix du modèle est une configuration par tenant et par usage (réponse courante, tâche lourde, résumé).
- `ToolContext` porte `TenantId`, `ConversationId`, `ContactId` et l'utilisateur effectif. **Ces valeurs viennent du serveur, jamais des arguments fournis par le modèle.**

### 8.2 Boucle d'exécution

1. Démarrer l'accusé de lecture et l'indicateur « en train d'écrire » (§8.7), puis charger le contexte : profil du tenant, résumé de la conversation, N derniers messages, fiche du contact, commande ouverte éventuelle.
2. Assembler le prompt : consignes globales → modèle d'activité (optionnel, préréglage de départ comme « boutique » ou « services ») → consignes du tenant → mode de la conversation (`Agent` ou `Waiting`, avec motif d'escalade et interdictions) → contexte conversationnel. Les contenus venant du client sont toujours placés dans des blocs délimités et déclarés comme non fiables.
3. Choisir le modèle (routage, §8.8), puis appeler le LLM avec la liste des tools autorisés pour ce tenant, ce palier et ce mode de conversation.
4. Si le modèle demande un tool : valider l'entrée par schéma, vérifier les droits et les règles métier, exécuter, renvoyer le résultat, itérer.
5. Plafonds stricts : nombre d'itérations (ex. 6), temps total, tokens. En cas de dépassement : réponse de repli et escalade.
6. Valider la réponse finale (voir 8.4), la découper si elle est longue, puis la mettre en file d'envoi avec la simulation de frappe (voir 8.7).
7. Enregistrer l'`AgentRun` complet (étapes, tokens, coût) pour audit, débogage et facturation.

### 8.3 Catalogue de tools (MVP)

| Tool | Effet | Garde-fous |
|---|---|---|
| `search_catalog` | Lecture produits, prix, stock | Lecture seule, filtrée par tenant |
| `get_knowledge` | Lecture FAQ, politiques | Lecture seule |
| `get_customer_profile` | Lecture fiche contact | Limité au contact courant |
| `create_or_update_order` | Brouillon de commande | Prix recalculés côté serveur, jamais fournis par le modèle |
| `generate_quote` | Devis PDF | Basé sur la commande en base |
| `confirm_order` | Passe en `Confirmed` | Exige l'accord explicite du client et un récapitulatif envoyé |
| `create_payment_link` | Lien de paiement | Montant lu depuis la commande, pas depuis le modèle |
| `escalate_to_human` | Passe en `Waiting`, notifie le responsable, prépare le dossier de transfert | Toujours disponible ; l'agent continue ensuite en mode restreint (§7.4) |
| `check_order_status` | Lecture statut | Limité aux commandes du contact |
| *(V2)* `find_slots`, `book_appointment` | Calendrier | Règles de disponibilité côté serveur |
| *(V2)* `generate_marketing_image` | Génération d'image | Quota par tenant, validation avant envoi |

### 8.4 Garde-fous de sécurité de l'agent

- **Injection de prompt** : le texte du client est une donnée, pas une instruction. Les tools sensibles ne dépendent pas de ce que le texte « ordonne » ; ils dépendent de règles serveur.
- **Aucun prix, remise ou statut de paiement ne provient du modèle.** Toute remise doit être une règle configurée du tenant, appliquée par le code.
- **Validation de sortie** : détection de fuite d'informations (prompt système, données d'un autre contact, secrets), de montants incohérents avec la commande, de promesses hors politique.
- **Escalade automatique** quand : demande explicite d'un humain, colère détectée, sujet hors périmètre, échec répété d'un tool, confiance faible, litige ou remboursement. L'escalade n'éteint pas l'agent : elle place la conversation en `Waiting` (§7.4).
- **Limitation de débit** par contact et par tenant (anti-abus, anti-boucle de coût).
- **Journal d'audit** de toute action à effet (commande, paiement, escalade).

### 8.5 Mémoire et contexte

- **Court terme** : derniers messages de la conversation.
- **Résumé glissant** : régénéré tous les N messages pour borner le coût.
- **Mémoire client** : faits stables sur le contact (préférences, historique d'achat), stockés structurés, pas en texte libre non contrôlé.
- **Recherche de connaissance** : en MVP, recherche plein texte PostgreSQL sur le catalogue et la FAQ. `pgvector` en V2 si la précision l'exige.
- **Multilingue** : français, anglais et langues locales selon le tenant ; la langue du contact est détectée et mémorisée.

### 8.6 Coût et suivi

Chaque appel LLM écrit un `UsageRecord` (tenant, modèle, tokens entrée/sortie, coût estimé). Des quotas et alertes par tenant empêchent le dépassement silencieux (§8.9). C'est la base de la facturation et du calcul de marge.

### 8.7 Simulation de frappe

Objectif : un client qui voit « lu » puis « en train d'écrire… » pendant que l'agent travaille perçoit une conversation vivante, pas un silence de dix secondes suivi d'un bloc de texte.

1. **Accusé de lecture** : dès le début du traitement (après le regroupement des messages), `MarkAsReadAsync`.
2. **Présence `composing` dès le début de la boucle**, pas à la fin : elle couvre le temps réel des appels LLM et des tools.
3. **Maintien** : la présence expire rapidement côté canal. Un `TypingKeepAlive`, lié au `CancellationToken` du run, la renouvelle à intervalle régulier tant que la boucle tourne (intervalle défini par `ProviderCapabilities`).
4. **Délai humanisé en fin de boucle** : si la réponse est prête très vite (salutation traitée par Haiku, par exemple), attendre un délai proportionnel à sa longueur (ordre de grandeur de 25 à 40 ms par caractère, borné entre 1 et 6 s), **en déduisant le temps déjà écoulé**. On n'ajoute jamais d'attente à une réponse déjà lente. Paramétrable par tenant, désactivable.
5. **Réponses en plusieurs bulles** : les longues réponses sont découpées en 2 ou 3 messages courts (aux paragraphes ou à la ponctuation, jamais au milieu d'un lien ou d'un montant), avec présence `composing` et courte pause entre deux bulles.
6. **Arrêt propre** : présence `paused` à l'envoi, en cas d'erreur ou d'annulation. Si un nouveau message client arrive pendant la rédaction, le run est annulé puis relancé avec le contexte complet.
7. **Abstraction** : `SetPresenceAsync` et `MarkAsReadAsync` sur `IChannelProvider` ; `ProviderCapabilities` indique si le canal les supporte, sinon l'appel est sans effet. Wuzapi propose des endpoints de présence et de lecture (à confirmer sur la version utilisée) ; pour WhatsApp Cloud API, le comportement exact de l'indicateur de frappe est à vérifier à l'implémentation.
8. **Budget de latence** : la simulation reste dans l'objectif de 10 s au 90e centile ; le délai humanisé est plafonné en conséquence.

### 8.8 Routage de modèles

Deux modèles Claude, derrière `ILlmClient`, choisis par un `IModelRouter` testable :

| Cas | Modèle |
|---|---|
| Salutations, FAQ simples, questions catalogue, statut de commande | **Haiku** : rapide et peu coûteux |
| Création ou modification de commande, devis, paiement, cas ambigus, ton délicat, litige | **Sonnet** : plus fiable pour les tools et le raisonnement |

Mécanisme :

1. **Règles déterministes d'abord** : commande ouverte (`Draft`, `Quoted`, `AwaitingPayment`), message qui appelle un tool d'écriture, ou mode `Waiting` à motif sensible → Sonnet. Sinon → Haiku.
2. **Montée de modèle** : si Haiku demande un tool d'écriture, échoue à la validation de sortie ou signale une faible confiance, le même tour est rejoué sur Sonnet (avec plafond d'itérations).
3. **Stabilité** : dès que Sonnet est enclenché pour un parcours de commande, la conversation y reste jusqu'à la fin du parcours, pour éviter un changement de ton en cours de vente.
4. **Configuration** : identifiants de modèles, seuils et règles vivent en configuration (par palier ou par tenant), jamais en dur dans le code.
5. **Mesure** : le jeu de scénarios d'évaluation (§16) suit le taux de montée de modèle, la qualité et le coût par conversation.

Note sur les versions : tu as cité Claude 3.5 Haiku et Sonnet. Au 26 novembre 2026, la génération courante est Haiku 5.5 et Sonnet 5.5 (`claude-haiku-5-5`, `claude-sonnet-5-5`), et les modèles 3.5 sont anciens et peuvent être retirés. Comme les identifiants sont en configuration, le choix se fait sans toucher au code ; à vérifier sur la documentation de l'API avant l'implémentation.

### 8.9 Quotas, paliers et recharges

Modèle commercial retenu : abonnement mensuel fixe par palier (Starter, Pro, d'autres ensuite) incluant un quota mensuel, avec recharge (top-up) quand le quota est atteint.

- **Unité du quota (décidée)** : les **conversations** sont le quota visible et facturé (compréhensible par le client), avec un **plafond technique de tokens** par conversation et par mois comme garde-fou de marge, afin qu'une conversation anormalement longue ou abusive ne ruine pas la marge.
- **Comptage** : compteurs atomiques Redis par tenant et par période (lecture rapide à chaque message), consolidés dans `UsageRecord`. Règle de comptage : une conversation = une fenêtre de 24 h par contact, comptée à la première réponse de l'agent dans cette fenêtre (alignée sur la fenêtre WhatsApp) ; les messages suivants de la même fenêtre ne comptent pas.
- **Seuils** : à 80 %, alerte au responsable (console et e-mail) avec proposition de recharge. À 100 %, nouvelle alerte et **le service continue** pendant une marge de tolérance paramétrable (ex. 10 %). Au-delà, mode dégradé jamais silencieux : les conversations avec commande ouverte sont menées à terme, les nouvelles conversations passent en `Waiting` (le client reçoit un message d'attente, le responsable traite) jusqu'à recharge ou renouvellement. Jamais de coupure sèche en pleine vente. *(Proposition à valider au PRD.)*
- **Recharge** : `QuotaTopUp` (volume, validité), consommée après le quota du palier. L'achat passe par un paiement encaissé par DVA Labs, distinct des comptes de paiement des tenants (§10). MVP : crédit manuel par un administrateur de la plateforme ; achat en libre-service en V2.
- **Le palier définit aussi** : nombre de connexions de canaux, nombre d'utilisateurs, tools disponibles, modèles autorisés et bornes de rétention.
- **Administration plateforme** : écran interne DVA Labs pour suivre l'usage, le coût LLM et la marge par tenant.

---

## 9. Canaux

### 9.1 Abstractions

```csharp
// Agent24.Channels.Application/Providers : reçoit la ChannelConnection (Domain), donc vit dans l'Application.
public interface IChannelProvider
{
    ChannelType Type { get; }
    bool VerifyWebhook(RawWebhook webhook, ChannelConnection connection);   // signature HMAC (Meta) ou secret (Wuzapi), temps constant
    Task<InboundMessage?> ParseWebhookAsync(RawWebhook webhook, ChannelConnection connection, CancellationToken ct);   // null = événement à ignorer
    Task<SendResult> SendAsync(OutboundMessage message, ChannelConnection connection, CancellationToken ct);
    Task MarkAsReadAsync(string contactId, string externalMessageId, ChannelConnection connection, CancellationToken ct);
    Task SetPresenceAsync(PresenceState state, string recipientId, ChannelConnection connection, CancellationToken ct); // Composing, Paused
    Task<ProviderCapabilities> GetCapabilitiesAsync(ChannelConnection connection, CancellationToken ct);
}
```

Les données canoniques (`InboundMessage`, `OutboundMessage`, `SendResult`, `ProviderCapabilities`, `PresenceState`) sont dans `Agent24.Channels.Contracts` : elles traversent le broker et seront lues par les modules Conversations et Agent, qui ne peuvent référencer que `Contracts` (D-036). `IChannelProviderRegistry` retrouve l'adaptateur d'un `ChannelType` ; ajouter un fournisseur, c'est enregistrer son `IChannelProvider`.

**Contrat des adaptateurs** (D-037) : sans état et en singleton (tout ce qui est propre au tenant vient de la `ChannelConnection`) ; un résultat prévisible du fournisseur est un `SendResult` en échec typé (`Transient`, `Rejected`, `ReplyWindowClosed`, `SessionDisconnected`), jamais une exception ; `MarkAsReadAsync` et `SetPresenceAsync` sont « au mieux » ; les accusés de livraison seront lus par une méthode ajoutée en M1.5.2.

`ProviderCapabilities` exprime les contraintes du canal (fenêtre de réponse, limites de texte et de légende, types et tailles de médias, support de l'indicateur de frappe et des accusés de lecture, intervalle de renouvellement de la présence), afin que le domaine n'ait pas de `if (whatsapp)` éparpillés. Elle porte aussi les contrôles purs : `CheckOutbound` (limites du canal) et `IsWithinReplyWindow` (fenêtre de 24 h).

### 9.2 WhatsApp : deux fournisseurs, une abstraction

| | Wuzapi (développement) | WhatsApp Cloud API (production) |
|---|---|---|
| Nature | Passerelle non officielle (protocole WhatsApp Web) | API officielle Meta |
| Usage | Dev et tests avec numéro dédié | Clients payants |
| Risque | Blocage du numéro, ruptures de compatibilité | Conforme, soumis à vérification Meta |
| Contraintes | Aucun template, pas de fenêtre imposée | Fenêtre de 24 h, templates approuvés |
| Webhook | Callbacks HTTP vers l'API | Webhooks signés (HMAC SHA-256) |

Décision : **Wuzapi uniquement en environnement de développement et de démonstration interne**. Un fournisseur non officiel ne sert pas de base commerciale. L'adaptateur `WhatsAppCloudChannelProvider` est écrit en parallèle dès le début (même contrat), pour que la bascule soit un changement de configuration. Les tests de contrat s'exécutent contre les deux implémentations.

Point de vigilance : tant que la vérification Meta n'est pas obtenue, ne pas promettre de service de production à un client. Lancer la démarche Meta Business en parallèle du développement.

### 9.3 Médias entrants

Images, notes vocales et documents sont téléchargés par un worker dédié, stockés dans l'object storage (chemin préfixé par tenant) pour 90 jours, puis référencés dans le message. Les images peuvent être analysées par le LLM quand c'est utile (photo d'un produit, par exemple). Le contenu téléchargé est traité comme non fiable (type vérifié, taille plafonnée, analyse antivirus si possible).

**Notes vocales : compréhension reportée en V2.** En MVP, la note vocale est stockée et visible dans la console, mais non transcrite. L'agent répond poliment qu'il ne traite pas encore les vocaux et invite le client à écrire son message ; le responsable peut l'écouter depuis la console. La transcription (et les langues locales parlées) arrive en V2.

---

## 10. Paiements

- **Abstraction** `IPaymentProvider` : `CreatePaymentAsync`, `ParseCallbackAsync`, `GetStatusAsync`, `RefundAsync` (optionnel).
- **MVP** : un **agrégateur de paiement** (mobile money, et carte selon l'agrégateur), ce qui évite les délais d'accès direct à l'API MTN MoMo. L'agrégateur est un adaptateur de `IPaymentProvider` ; la connexion directe MTN MoMo, Stripe et PayPal viennent derrière la même interface.
- **Agrégateur retenu : FedaPay** (adaptateur `FedaPayPaymentProvider`). Les webhooks arrivent avec un en-tête `X-FEDAPAY-SIGNATURE` et un secret propre à chaque endpoint (secrets distincts en test et en production). La documentation consultée ne précise ni l'algorithme de signature ni la politique de rejeu : à vérifier avant l'implémentation, avec les opérateurs couverts et les frais. En attendant, la **réconciliation périodique** reste indispensable.
- **Machine à états** de `PaymentRequest` : `Created → Pending → Succeeded | Failed | Expired`, transitions contrôlées par le domaine, aucune régression d'état.
- **Callback** : vérifié (signature ou rappel de statut auprès du fournisseur), enregistré brut (`PaymentEvent`), traité de façon idempotente par `ExternalReference`.
- **Réconciliation** : job périodique qui interroge le fournisseur pour tout paiement `Pending` plus ancien que X minutes, afin de rattraper les callbacks perdus.
- **Expiration** : les liens expirent ; l'agent peut en proposer un nouveau.
- **Règle d'or** : l'agent n'annonce « paiement reçu » qu'à réception de l'événement `PaymentSucceeded`, jamais sur la parole du client ni d'une capture d'écran.
- **Secrets** : clés fournisseur stockées chiffrées par tenant. Chaque tenant encaisse sur **son propre compte** fournisseur ; 24Agent n'encaisse pas pour le compte du tenant (évite le statut d'intermédiaire financier). À confirmer juridiquement.

---

## 11. Multi-tenant

### 11.1 Modèle

**Base partagée, schéma par module, colonne `tenant_id` sur toute table métier.** C'est le meilleur compromis coût / simplicité à l'échelle visée. Un tenant très volumineux pourra être migré vers une base dédiée plus tard (le `tenant_id` et le `DbContext` par module facilitent cette extraction).

### 11.2 Résolution du tenant

| Contexte | Source du tenant |
|---|---|
| Webhook entrant | `connectionId` dans l'URL → `ChannelConnection.TenantId` |
| API console | Claim `tenant_id` du JWT (jamais un paramètre fourni par le client) |
| Worker | Porté par le message (en-tête d'enveloppe), restauré dans `ITenantContext` |
| Job planifié | Itération explicite sur les tenants, un scope par tenant |

### 11.3 Double barrière

1. **Applicative** : filtre global EF Core (`HasQueryFilter(e => e.TenantId == _tenant.Id)`) et intercepteur `SaveChanges` qui renseigne et verrouille `TenantId`.
2. **Base de données** : Row-Level Security PostgreSQL. La connexion exécute `SET app.tenant_id = '<id>'` (via `set_config` local à la transaction) et chaque table porte une politique `USING (tenant_id = current_setting('app.tenant_id')::uuid)`. L'utilisateur applicatif n'est pas propriétaire des tables (sinon la RLS est contournée).

Les accès inter-tenants légitimes (administration DVA Labs, jobs globaux) utilisent un rôle PostgreSQL distinct, tracé et restreint.

### 11.4 Isolation des ressources

- Redis : préfixe de clés par tenant.
- Object storage : préfixe par tenant, URL signées à durée courte.
- Quotas et rate limiting par tenant (messages/minute, tokens/jour, appels de tools).
- Un tenant bruyant ne doit pas affamer les autres : files et workers avec limites de concurrence par tenant.

### 11.5 Tests

Une suite de tests d'intégration dédiée vérifie, pour chaque agrégat, qu'une requête du tenant A ne voit jamais les données du tenant B, applicativement **et** en contournant le filtre EF (pour valider la RLS).

---

## 12. Sécurité

| Sujet | Mesure |
|---|---|
| Authentification console | JWT à courte durée + refresh token, MFA pour `Owner` et `Manager` |
| Autorisation | Rôles par tenant, politiques ASP.NET Core, vérification systématique du tenant |
| Webhooks | Signature vérifiée, comparaison à temps constant, horodatage anti-rejeu |
| Secrets de tenant | Chiffrement applicatif (AES-GCM) avec clé enveloppe (Key Vault / KMS), rotation possible |
| Secrets d'infra | Gestionnaire de secrets, jamais dans le dépôt ni dans les logs |
| Données personnelles | Minimisation, chiffrement au repos et en transit, rétention définie en §12.1 |
| Conformité | Droit d'accès, d'effacement et d'export des données d'un contact (alignement RGPD et loi béninoise sur les données personnelles) |
| Logs | Masquage des numéros, tokens et contenus sensibles |
| Dépendances | Analyse des vulnérabilités en CI, mise à jour régulière |
| Entrées | Validation stricte (FluentValidation), plafonds de taille, protection SSRF sur tout téléchargement d'URL |
| Console web | CORS strict, en-têtes de sécurité, protection CSRF si cookies |
| Journal d'audit | Actions des utilisateurs de la console et actions à effet de l'agent, immuable |

Un consentement marketing explicite est enregistré par contact avant tout message proactif (relance, promotion).

### 12.1 Rétention des données

| Donnée | Durée | Remarque |
|---|---|---|
| Messages (historique) | 12 mois | Purge physique par lots |
| Commandes et devis | 12 mois | Hors documents comptables, voir la réserve ci-dessous |
| Médias bruts (vocaux, images envoyées par les clients) | 90 jours | Objets R2 supprimés, référence marquée `Purged` |
| Images produits du catalogue | Tant que le produit existe | Données du tenant, pas des médias clients |
| Webhooks bruts (`InboundWebhookLog`) | 30 jours *(proposé)* | Audit et rejeu |
| `AgentRun` (traces de l'agent) | 12 mois *(proposé)* | Contient du contenu de conversation |
| Journal d'audit | 12 mois minimum *(proposé)* | Actions de la console et de l'agent |

- **Purge automatique** : job planifié quotidien (Hangfire ou Quartz), exécuté hors heures de pointe, par lots, idempotent, avec un scope par tenant et un journal du nombre d'éléments purgés.
- Les durées sont des valeurs par défaut de la plateforme ; chaque tenant peut les ajuster dans les bornes de son palier.
- Le contact et les statistiques agrégées sont conservés ; seuls les contenus (messages, médias) sont supprimés.
- **Droit à l'effacement** : purge à la demande d'un contact, immédiate.
- **Réserve à vérifier** : l'obligation légale de conserver les documents comptables (factures) peut dépasser 12 mois selon le pays du tenant. Les factures et leur numérotation sont donc traitées à part, avec la durée légale du pays concerné.

---

## 13. Console de supervision

- **API** : conversations (liste, filtres, détail), messages, commandes, paiements, contacts, catalogue, configuration de l'agent, connexions de canaux, utilisation et coûts.
- **Temps réel (SignalR)** : un groupe par tenant (`tenant:{id}`) et par conversation ouverte. Événements : nouveau message, changement de mode, escalade, commande, paiement.
- **File d'attente** : les conversations en `Waiting` apparaissent en tête, triées par ancienneté, avec le motif de l'escalade et le dossier de transfert (résumé, informations déjà recueillies par l'agent).
- **Reprise en main** : un opérateur clique « Prendre la main » → `ConversationMode = Human`, l'agent se tait ; « Rendre à l'agent » rétablit le mode `Agent`. Envoyer un message depuis la console prend aussi la main automatiquement. Un message humain passe par le même pipeline sortant.
- **Bac à sable** : un écran de test où le tenant dialogue avec son agent sans passer par un vrai canal (indispensable pour configurer et valider les consignes).
- **Notifications du responsable** : escalade notifiée sur la console (badge et son), par e-mail et par notification push du navigateur. Le responsable répond **uniquement depuis la console** (décision produit : pas de réponse via WhatsApp) ; les notifications ne servent qu'à l'y amener.

---

## 14. Observabilité et exploitation

- **Traces** OpenTelemetry de bout en bout : webhook → file → worker → appel LLM → envoi. Le `trace_id` est stocké sur l'`AgentRun` et le message.
- **Logs** Serilog structurés avec propriétés `TenantId`, `ConversationId`, `AgentRunId`.
- **Métriques clés** : latence de réponse (réception → envoi), taux d'escalade, taux d'échec des tools, tokens et coût par tenant, profondeur des files, messages en dead-letter, taux de conversion en commande, paiements en attente.
- **Alertes** : file qui s'allonge, taux d'erreur LLM, session de canal déconnectée, callbacks de paiement en retard.
- **Health checks** : base, Redis, broker, fournisseur LLM, état des connexions de canaux. *Livré en M0.7.1 : PostgreSQL (API, Worker, Scheduler) et RabbitMQ (Worker) ; `/health/live` et `/health/ready` sur l'API, état écrit dans les logs pour les hôtes sans HTTP. Redis, LLM et canaux s'ajouteront avec leur code.*
- **Migrations** : EF Core par module, appliquées par un job de déploiement dédié (jamais au démarrage de l'API en production).
- **Sauvegardes** PostgreSQL avec restauration testée ; rétention des webhooks bruts bornée.
- **Environnements** : `dev` (docker-compose, Wuzapi, numéro de test), `staging` (Cloud API sandbox), `prod`.
- **Hébergement (VPS Linux, ADR-012)** : tout en conteneurs via Docker Compose (`api`, `worker`, PostgreSQL, Redis, RabbitMQ ; le stockage d'objets est externe, sur Cloudflare R2), reverse proxy avec TLS automatique (Caddy ou Nginx), pare-feu et SSH par clés, déploiement par CI/CD, sauvegardes PostgreSQL chiffrées et **copiées hors du VPS** (par exemple dans un bucket R2 dédié, distinct de celui des médias). Un VPS unique est un point de défaillance unique : acceptable pour le MVP, à compenser par des sauvegardes testées et une procédure de restauration documentée. Le passage à plusieurs serveurs (base séparée, workers supplémentaires) reste possible sans changer l'architecture logique.

---

## 15. Performance et dimensionnement

Hypothèse de départ : un tenant « boutique » traite 100 à 1 000 conversations par jour, soit quelques milliers de messages. Avec 100 tenants, on reste dans l'ordre de **100 000 à 1 000 000 de messages par jour**, soit une charge moyenne modeste mais avec des **pics** (promotions, heures de pointe).

- Le goulot est le **LLM** (latence de 2 à 15 s par réponse et coût), pas la base de données. Le design asynchrone et les workers horizontaux absorbent les pics.
- **Objectif de latence** : réponse envoyée en moins de 10 s au 90e centile en conditions normales ; accusé de « frappe en cours » (indicateur de saisie) quand le canal le permet.
- **Partitionnement** de la table `messages` par mois et/ou par tenant dès que le volume l'exige.
- **Cache** du catalogue par tenant (Redis) avec invalidation sur modification.
- **Optimisation des coûts LLM** : *prompt caching* du bloc système, modèle léger pour les messages simples (routage par complexité), résumés pour borner le contexte.

---

## 16. Stratégie de test

| Niveau | Contenu |
|---|---|
| Unitaires | Domaine (règles de commande, états de paiement, mode de conversation) |
| Architecture | `NetArchTest` : dépendances entre modules et couches |
| Intégration | PostgreSQL (dont RLS), RabbitMQ, Redis du docker-compose en local et service container en CI ; base jetable par classe de test ; idempotence et outbox |
| Contrat | Mêmes tests pour Wuzapi et Cloud API ; mêmes tests pour chaque `ILlmClient` |
| Agent | Jeu de **scénarios de conversation** rejoués (commande complète, demande hors périmètre, tentative d'injection, demande de remise, escalade, client qui réécrit pendant l'attente d'un humain, montée de Haiku vers Sonnet) avec LLM simulé, puis évaluation périodique avec un vrai modèle |
| Sécurité | Isolation inter-tenants, signatures de webhook invalides, rejeu |
| Charge | Pics de messages, files, verrous de conversation |

Les scénarios d'agent forment un **jeu d'évaluation versionné** : chaque changement de prompt ou de modèle doit le passer avant déploiement.

---

## 17. Décisions d'architecture (ADR)

| N° | Décision | Statut | Justification |
|---|---|---|---|
| 001 | Monolithe modulaire, Clean Architecture par module | Retenue | Équipe réduite, évolutivité préservée par les frontières de modules |
| 002 | PostgreSQL, base partagée, `tenant_id` + filtres EF + RLS | Retenue | Coût maîtrisé, double barrière d'isolation |
| 003 | RabbitMQ + MassTransit, outbox/inbox | Remplacée par 022 | Fiabilité, partitionnement par conversation, rejeu |
| 004 | Dispatcher CQRS : implémentation maison | Retenue | Pas de dépendance ni de risque de licence ; le besoin (handlers, pipeline de behaviors) est simple à couvrir |
| 005 | Orchestrateur d'agent maison au-dessus de `ILlmClient` | Retenue | Contrôle total des tools, du coût et de l'audit ; pas de dépendance à un framework d'agent |
| 006 | Wuzapi en dev uniquement, Cloud API en production | Retenue | Fournisseur non officiel inacceptable pour un service payant |
| 007 | Chaque tenant encaisse sur son propre compte de paiement | Retenue sous réserve juridique | Éviter le statut d'intermédiaire financier |
| 008 | SignalR pour le temps réel de la console | Retenue | Natif .NET |
| 009 | Authentification : ASP.NET Core Identity + JWT | Retenue | Simplicité, maîtrise de la stack ; OIDC/SSO reportable si un client l'exige |
| 010 | Frontend de la console : Blazor Server | Retenue | Même langage que le backend, temps réel natif (circuit SignalR), développement rapide. Contraintes : connexion stable requise, état serveur par circuit, reconnexion à soigner, sessions persistantes si plusieurs instances |
| 011 | LLM : Claude, routage Haiku (salutations, FAQ) et Sonnet (commandes, cas complexes), derrière `ILlmClient` | Retenue | Coût et latence maîtrisés ; identifiants de modèles en configuration (§8.8) |
| 012 | Hébergement : VPS Linux | Retenue | Coût minimal pour le MVP ; sauvegardes hors-site obligatoires |
| 013 | En mode `Waiting`, l'agent continue de répondre en mode restreint | Retenue | Ne jamais laisser un client sans réponse tant qu'aucun humain n'a pris la main (§7.4) |
| 014 | Produit générique, validé sur un tenant de démo, pas de client pilote | Retenue | Éviter un produit taillé pour un seul client ; tout est configuration |
| 015 | Rétention : 12 mois (messages, commandes), 90 jours (médias bruts) | Retenue | Voir §12.1 ; réserve sur les documents comptables légaux |
| 016 | Tarification par paliers avec quota, alertes et recharges, sans coupure brutale | Retenue | Protège la marge sans bloquer une vente en cours (§8.9) |
| 017 | Le responsable répond uniquement via la console | Retenue | Un seul point d'intervention humaine, traçable |
| 018 | Paiement du MVP via l'agrégateur FedaPay ; connexion directe MTN MoMo en V2 | Retenue | Évite les délais d'accès à l'API MTN ; même interface `IPaymentProvider` |
| 019 | Quota exprimé en conversations, plafond de tokens en garde-fou | Retenue | Compréhensible par le client, marge protégée (§8.9) |
| 020 | Stockage d'objets : Cloudflare R2 via l'API S3, derrière une abstraction `IObjectStorage` ; plus de MinIO | Retenue | MinIO community est archivé et son image Docker Hub retirée ; R2 évite d'exploiter un serveur de stockage et sert aussi de destination hors-VPS pour les sauvegardes. Un bucket par environnement, jetons limités au bucket. Le code ne dépend que de l'API S3 : changement de fournisseur possible par configuration |
| 021 | Tests d'intégration : contre les services du docker-compose (local) et des service containers (CI), pas Testcontainers | Retenue, à réévaluer | Docker tourne dans WSL chez Armistice : Testcontainers, lancé depuis Windows, n'atteint pas facilement le démon. Une base jetable par classe de test préserve l'isolation. Les tests exigent donc `docker compose up -d` |
| 022 | Messagerie : `RabbitMQ.Client` et code maison (outbox, inbox, relais, consommateurs) ; RabbitMQ 4.4 | Retenue | MassTransit v9 exige une licence (remise de 100 % annoncée sous 1 M$ de revenu annuel, sans support) et le support de la v8 s'arrête le 31/12/2026. Besoin restreint ici. Contrepartie : reconnexion, confirmations, relances et dead-letter sont à notre charge et couvertes par des tests |

---
| 023 | Résolution du tenant au login : e-mail unique sur la plateforme et fonctions SQL `SECURITY DEFINER` (rôle `agent24_auth`, sans LOGIN, accès par colonnes) qui ne renvoient que l'identifiant du tenant | Retenue (à confirmer) | Le login précède la connaissance du tenant ; la RLS en échec fermé ne montre rien. Aucun rôle applicatif ne contourne la RLS. Alternative écartée : slug de tenant saisi au login |

## 18. Risques majeurs

| Risque | Impact | Mitigation |
|---|---|---|
| Délai ou refus de vérification Meta | Pas de production WhatsApp officielle | Lancer la démarche dès maintenant ; Wuzapi pour développer en attendant |
| Blocage du numéro de test Wuzapi | Perte de l'environnement de dev | Numéro dédié, volume faible, jamais de numéro client |
| Hallucination (prix, promesses) | Perte de confiance, litiges | Données uniquement via tools, validation de sortie, escalade |
| Injection de prompt | Fuite ou action non voulue | Séparation instruction/donnée, règles serveur, tools à moindre privilège |
| Coût LLM non maîtrisé | Marge négative | Quotas, suivi par tenant, routage de modèles, prompt caching |
| Callbacks de paiement perdus | Commandes payées non reconnues | Réconciliation périodique |
| Fuite inter-tenants | Risque existentiel | RLS, tests d'isolation, revue de sécurité |
| Dépendance à un fournisseur LLM | Rupture, hausse de prix | Abstraction `ILlmClient`, jeu d'évaluation pour changer de modèle |
| Conformité données personnelles | Sanctions, perte de clients | Rétention configurable, export/effacement, consentement |
| Équipe réduite, périmètre large | Retard | MVP strict, un canal, un paiement, un tenant de démo |
| VPS unique | Indisponibilité, perte de données | Sauvegardes chiffrées hors-site, restauration testée, supervision |
| Client sans réponse en attendant un humain | Vente perdue, frustration | Mode `Waiting` où l'agent répond, re-notification du responsable, suivi du délai de prise en charge |

---

## 19. Questions tranchées et questions restantes

**Tranchées (v0.2)**

- Réponse du responsable : uniquement depuis la console.
- Rétention : 12 mois (messages, commandes), 90 jours (médias bruts).
- Tarification : paliers avec quota mensuel, alertes et recharges.
- Langues : français en priorité absolue ; le LLM répond naturellement en anglais ou en français familier ; langues parlées (vocaux) en V2.
- Pilote : aucun. Le produit est générique et validé sur un tenant de démo interne.

**Restantes, non bloquantes**

1. Pays et cadre légal de la facturation (numérotation, mentions, TVA), et durée légale de conservation des factures.
2. Valeurs chiffrées des paliers (nombre de conversations, prix), à calibrer avec le coût réel mesuré sur le tenant de démo.
3. Comportement exact après dépassement du quota (marge de tolérance, mode dégradé).
4. Valeurs par défaut du mode d'attente : délai avant re-notification, inactivité humaine avant retour à l'agent.
5. Vérifications FedaPay avant le module Payments : algorithme de signature des webhooks, politique de rejeu, comportement du sandbox, opérateurs couverts, frais.

---

## 20. Prochaines étapes

1. Relecture de la v0.2 (tous les ADR bloquants sont tranchés).
2. Rédaction du **PRD** (`02-prd.md`) : personas, parcours, exigences fonctionnelles et critères d'acceptation.
3. Rédaction du **PLAN** (`03-plan.md`) : jalons, découpage en lots, ordre de construction.
4. Squelette de la solution et pipeline « agent écho » de bout en bout (webhook Wuzapi → file → worker → réponse), avant d'y brancher le LLM.
