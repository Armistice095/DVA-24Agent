# Journal de bord de 24Agent

*24Agent by DVA Labs* · Document vivant : on y **ajoute** des entrées, on n'en supprime pas.

Fuseau horaire : Africa/Porto-Novo (UTC+01:00). Les heures marquées `~` sont approximatives (heure du message qui a déclenché le travail).

---

## Comment tenir ce journal

**Quand écrire une entrée** : dès qu'un fait notable se produit : décision, livrable, code important, démarche externe, incident, blocage, changement de plan, jalon ou tâche terminés.

**Où** : à la fin de la section « Chronologie », sous le titre du jour (`### AAAA-MM-JJ`). Les plus récentes sont en bas.

**Format d'une entrée** :

```
#### HH:MM · Auteur · Type · Titre court
- **Quoi** : ce qui a été fait ou décidé.
- **Pourquoi / détails** : contexte, raison, alternatives écartées (si utile).
- **Références** : fichiers, tâches du plan (ex. M1.2.3), ADR, exigences (FR-…).
```

**Auteurs** : `Armistice` (fondateur, DVA Labs), `Claude` (assistant de conception et de développement). Ajouter les noms de toute personne qui rejoint le projet.

**Types** : `Décision` · `Livrable` · `Code` · `Démarche externe` · `Incident` · `Blocage` · `Changement de plan` · `Test / mesure` · `Note`.

**Règles**
1. Chaque décision importante est aussi ajoutée au **registre des décisions** ci-dessous.
2. Chaque tâche terminée du plan (`docs/04-plan-detaille.md`) est mentionnée ici avec son identifiant, puis cochée dans le plan.
3. Les points ouverts vont dans « Points en suspens » ; on les retire (en le notant dans la chronologie) quand ils sont traités.

---

## Registre des décisions

| ID | Date | Décision | Décidée par | Référence |
|---|---|---|---|---|
| D-001 | 2026-11-26 | WhatsApp : Wuzapi en développement (numéro de test), WhatsApp Cloud API en production | Armistice | ADR-006 |
| D-002 | 2026-11-26 | Recommandations d'architecture validées : monolithe modulaire en Clean Architecture, PostgreSQL multi-tenant avec RLS, pipeline asynchrone avec outbox, RabbitMQ, SignalR | Armistice | ADR-001, 002, 003, 008 |
| D-003 | 2026-11-26 | Commencer par l'architecture détaillée avant le code | Armistice | `01-architecture.md` |
| D-004 | 2026-11-26 | Dispatcher CQRS : implémentation maison | Armistice | ADR-004 |
| D-005 | 2026-11-26 | Authentification de la console : ASP.NET Core Identity + JWT | Armistice | ADR-009 |
| D-006 | 2026-11-26 | Console : Blazor, puis **Blazor Server** précisé à 11:32 | Armistice | ADR-010 |
| D-007 | 2026-11-26 | LLM : Claude, routage Haiku (salutations, FAQ) et Sonnet (commandes complexes). Versions exactes à confirmer : la génération courante est Haiku 5.5 et Sonnet 5.5 | Armistice | ADR-011 |
| D-008 | 2026-11-26 | Hébergement : VPS Linux | Armistice | ADR-012 |
| D-009 | 2026-11-26 | En mode `Waiting`, l'agent continue de répondre en mode restreint tant qu'un humain n'a pas pris la main | Armistice | ADR-013, `01-architecture.md` §7.4 |
| D-010 | 2026-11-26 | Simulation de frappe (« en train d'écrire ») dans la boucle d'exécution | Armistice | `01-architecture.md` §8.7 |
| D-011 | 2026-11-26 | Pas de client pilote : produit générique, validé sur un tenant de démo interne | Armistice | ADR-014 |
| D-012 | 2026-11-26 | Le responsable répond uniquement depuis la console (pas via WhatsApp) | Armistice | ADR-017 |
| D-013 | 2026-11-26 | Rétention : 12 mois (messages, commandes), 90 jours (médias bruts), purge automatique. Réserve sur la durée légale des factures | Armistice | ADR-015, §12.1 |
| D-014 | 2026-11-26 | Tarification : abonnement par paliers, quota, alertes, recharges (top-up), sans coupure brutale | Armistice | ADR-016, FR-902 à FR-905 |
| D-015 | 2026-11-26 | Langues : français en priorité absolue, le LLM répond naturellement en anglais ou en français familier ; langues parlées (vocaux) en V2 | Armistice | FR-204, FR-401 |
| D-016 | 2026-11-26 | Paiement du MVP via un agrégateur (au lieu de MTN MoMo direct, trop long à obtenir) | Armistice | ADR-018 |
| D-017 | 2026-11-26 | Unité du quota : la conversation (fenêtre de 24 h par contact), avec plafond de tokens en garde-fou. Choix délégué à Claude par Armistice | Claude (délégation d'Armistice) | ADR-019, FR-908 |
| D-018 | 2026-11-26 | Agrégateur retenu : FedaPay | Armistice | ADR-018 |
| D-019 | 2026-11-26 | Méthode de travail : Claude livre le code en zip ; Armistice compile, configure, exécute les tests et remonte les erreurs ; on itère | Armistice | — |
| D-020 | 2026-11-27 | Stockage d'objets : Cloudflare R2 (API S3), abandon de MinIO | Armistice | ADR-020 |
| D-021 | 2026-11-27 | Règle de synchronisation : à chaque modification du projet, Claude envoie un zip complet à jour, pour que Claude et Armistice aient toujours la même version | Armistice | — |
| D-022 | 2026-11-27 | Tests d'intégration contre les services du docker-compose (local) et des service containers (CI), au lieu de Testcontainers, car Docker tourne dans WSL | Claude (à confirmer par Armistice) | ADR-021 |
| D-023 | 2026-11-27 | MassTransit abandonné : `RabbitMQ.Client` et code maison | Armistice | ADR-022 |
| D-024 | 2026-11-27 | RabbitMQ 4.4 (au lieu de 3) : relance différée native des files quorum ; la série 3.13 n'a plus de support communautaire | Claude (à confirmer par Armistice) | ADR-022 |
| D-025 | 2026-11-27 | CS-M0.3 reformulé : « jamais perdu, un seul effet » au lieu de « publié une seule fois », impossible à garantir entre la base et le broker | Claude (à confirmer par Armistice) | CS-M0.3, `01-architecture.md` §7.3 |
| D-026 | 2026-11-27 | Claude ne compile pas : Armistice compile et teste sur sa machine, puis remonte les erreurs | Armistice | D-019 |
| D-027 | 2026-11-28 | Résolution du tenant au login par fonctions `SECURITY DEFINER` détenues par le rôle `agent24_auth` (sans LOGIN, SELECT par colonnes) | Claude (à confirmer par Armistice) | ADR-023 |
| D-028 | 2026-11-28 | E-mail unique sur toute la plateforme : un utilisateur appartient à un seul tenant au MVP | Claude (à confirmer par Armistice) | ADR-023, `TenancySchema` |
| D-029 | 2026-11-28 | Schéma « tenancy » appliqué par un script SQL rejouable (`db:migrate`) plutôt que par des migrations EF : pas d'instantané EF à maintenir à la main. À réexaminer avant M1 | Claude (à confirmer par Armistice) | `TenancySchema.cs` |
| D-030 | 2026-11-28 | Les endpoints `/auth/*` appellent `IAuthService` sans dispatcher (ils précèdent le tenant) ; les commandes et handlers d'auth inutilisés sont supprimés | Claude (à confirmer par Armistice) | `AuthEndpoints.cs` |
| D-031 | 2026-11-28 | Traces OpenTelemetry exportées vers Seq en OTLP (pas de Jaeger ni de collecteur en dev) ; pas d'instrumentation EF Core (paquet en bêta seulement), les commandes SQL sont tracées par la source « Npgsql » ; métriques repoussées (S-21) | Claude (à confirmer par Armistice) | M0.7.1, `01-architecture.md` §14 |
| D-032 | 2026-11-28 | Versions NuGet figées (exactes) dans `Directory.Packages.props`, flottantes désactivées ; mises à jour proposées par Dependabot (hebdomadaire, groupées) et validées par la CI ; exemption `NU1608` retirée | Claude (à confirmer par Armistice) | CS-M0.1, S-13 |
| D-033 | 2026-11-28 | Schéma « channels » appliqué par un script SQL rejouable (`ChannelsSchema`), comme « tenancy » : D-029 réexaminé avant M1 et **conservé** (pas d'instantané EF à maintenir à la main). `db:migrate` applique tous les modules par `SchemaMigrator` (CompositionRoot) | Claude (à confirmer par Armistice) | D-029, M1.1.1 |
| D-034 | 2026-11-28 | Protection des secrets de tenant : abstraction `ISecretProtector` (Application.Abstractions, réutilisable par Payments), implémentation AES-256-GCM (Infrastructure.Core). Format `v1:{idDeClé}:{base64(nonce \| étiquette \| chiffré)}`, contexte authentifié (tenant, connexion, champ) qui interdit de recopier un chiffré d'une ligne ou d'un tenant à l'autre. Clés lues dans la configuration (`SecretProtection`), plusieurs clés possibles pour la rotation ; un KMS pourra les fournir plus tard sans changer le format | Claude (à confirmer par Armistice) | M1.1.1, `01-architecture.md` §12 |
| D-035 | 2026-11-28 | `ChannelConnection` : secrets du fournisseur en un seul bloc JSON chiffré (chaque canal choisit ses clés) ; secret de webhook **chiffré et non haché** (la signature HMAC de Meta exige de le connaître) ; identifiant externe unique par tenant et par type de canal (index partiel, nul autorisé tant que non couplé) | Claude (à confirmer par Armistice) | M1.1.1 |
| D-036 | 2026-11-28 | Emplacement du contrat de canal : les **données canoniques** (`InboundMessage`, `OutboundMessage`, `SendResult`, `ProviderCapabilities`, `PresenceState`) dans `Channels.Contracts`, car elles traversent le broker et Conversations et Agent ne peuvent lire que `Contracts` ; `IChannelProvider`, `RawWebhook` et `IChannelProviderRegistry` dans `Channels.Application`, car l'interface reçoit la `ChannelConnection` (Domain). Nouveau test d'architecture : `Contracts` ne dépend pas des couches internes de son module | Claude (à confirmer par Armistice) | M1.1.2, `01-architecture.md` §9.1 |
| D-037 | 2026-11-28 | Écarts à `01-architecture.md` §9.1 : (a) ajout de `VerifyWebhook` (synchrone), car M1.2.1 exige la vérification et elle dépend du fournisseur ; (b) `MarkAsReadAsync(contactId, externalMessageId, …)` : Wuzapi exige la conversation en plus du message ; (c) `SendResult` à échec typé (`Transient`, `Rejected`, `ReplyWindowClosed`, `SessionDisconnected`) et adaptateurs qui **ne lèvent pas** pour un résultat prévisible, pour que M1.5.1 décide entre reprise et échec définitif ; (d) les accusés de livraison ne passent pas par `ParseWebhookAsync` (qui renvoie `null` pour tout événement à ignorer) : une méthode dédiée sera ajoutée en M1.5.2 | Claude (à confirmer par Armistice) | M1.1.2, M1.2.1, M1.5.1, M1.5.2 |
| D-038 | 2026-11-28 | Messages canoniques = enregistrements simples et sérialisables avec une méthode `Validate()` (pas de constructeurs gardés : ils traversent le broker en JSON). Les limites d'un canal sont appliquées par `ProviderCapabilities.CheckOutbound` avant l'appel réseau. Médias sortants référencés par **URL https signée** (taille connue, vérifiée contre les limites), le fournisseur les récupère ou les transmet. Les identités sont canoniques (WhatsApp : numéro en chiffres seuls). Non retenu pour l'instant : `DownloadMediaAsync` (ajouté en M1.3.3), templates WhatsApp (FR-206, plus tard), groupes (ignorés) | Claude (à confirmer par Armistice) | M1.1.2, M1.3.3, FR-206 |
| D-039 | 2026-11-28 | Développement dans le cloud : **GitHub Codespaces** avec un devcontainer à base de docker compose (conteneur .NET 10 + services de `deploy/dev/docker-compose.yml` réutilisés tels quels). Les hôtes (`postgres`, `rabbitmq`, `seq`) sont injectés par variables d'environnement, sans modifier `appsettings.Development.json`. Cause : poste local à 4 Go de RAM | Armistice | `.devcontainer/` |
| D-040 | 2026-11-28 | Adaptateur Wuzapi : secrets de connexion `userToken` (obligatoire) et `baseUrl` (facultatif, sinon `Wuzapi:BaseUrl`). Authenticité des webhooks : signature `x-hmac-signature` (HMAC-SHA256 du corps brut, clé = secret de webhook de la connexion, Wuzapi configuré avec `WEBHOOK_FORMAT=json`), **ou** paramètre d'URL `secret` ; une signature présente mais fausse est refusée sans repli sur l'URL. Comparaisons en temps constant | Claude (à confirmer par Armistice) | M1.1.3, M1.2.1 |
| D-041 | 2026-11-28 | Médias sortants Wuzapi : l'API n'accepte que du base64, pas d'URL. L'adaptateur télécharge donc l'URL signée (taille bornée, lue en flux) puis l'encode. Plafonds : image 5 Mo (PNG et JPEG seulement), document 16 Mo, réglables (`Wuzapi:MaxImageBytes`, `MaxDocumentBytes`). L'identifiant du message 24Agent est transmis comme `Id` pour dédoublonner les reprises | Claude (à confirmer par Armistice) | M1.1.3, M1.5.1 |
| D-042 | 2026-11-28 | Adaptateur désactivé par défaut (`Wuzapi:Enabled` faux), activé seulement dans `appsettings.Development.json` (D-001 : jamais en production). Résilience par `Microsoft.Extensions.Http.Resilience` 10.0.0 (Polly v8, **nouvelle dépendance**) : 2 reprises sur 408, 429, 5xx et erreurs réseau, délai par tentative 10 s, total 30 s, coupe-circuit. Une connexion à Wuzapi perdue (401, 403, « no session ») est un `SessionDisconnected`, pas une reprise | Claude (à confirmer par Armistice) | M1.1.3, D-001 |
| D-043 | 2026-11-28 | Un expéditeur identifié seulement par un LID (`…@lid`) sans numéro associé (`SenderAlt`) est **ignoré** plutôt que traité comme un numéro de téléphone, qui serait faux et ferait échouer la réponse. À revoir selon la capture réelle (S-30) | Claude (à confirmer par Armistice) | M1.1.3, S-30 |

---

## Points en suspens

| # | Point | Lié à | Échéance / déclencheur |
|---|---|---|---|
| S-01 | Lancer les démarches externes X1 à X7 (Meta, FedaPay, clé Anthropic, VPS, numéro de test, cadre légal, tarifs) | `04-plan-detaille.md`, pistes externes | Maintenant |
| S-02 | Vérifier la signature des webhooks FedaPay (algorithme), la politique de rejeu, le sandbox, les opérateurs couverts et les frais | M6.0.1 | Avant M6 |
| S-03 | Fixer les valeurs chiffrées des paliers Starter et Pro (Q1) | M7.6.1 | Après mesure du coût en M3 |
| S-04 | Cadre légal de facturation du pays de lancement et durée de conservation des factures (Q3) | X6, M5, M8.1.2 | Avant M5 |
| S-05 | Valeurs par défaut du mode d'attente : délai de re-notification, inactivité humaine, assouplissement par motif (Q4, Q8) | M4 | Pendant M4 |
| S-06 | Confirmer les versions exactes des modèles Claude à utiliser (Haiku et Sonnet de la génération courante) | M3.1.3 | Avant M3 |
| ~~S-07~~ | ~~Premier commit Git, hébergeur et CI~~ : **fait** : dépôt GitHub `Armistice095/24Agent`, CI GitHub Actions verte (commit « First deploy ») | M0.2.2 | Clos |
| S-08 | Mode d'authentification de la console Blazor Server (cookie ou JWT) | M2.3.1 | Avant M2 |
| ~~S-09~~ | ~~Premier build sur la machine d'Armistice~~ : **fait** le 27/11 : restore, build et 64 tests verts | M0.2.3, M0.3.3 | Clos |
| ~~S-10~~ | ~~Lancer `docker compose up -d`~~ : **fait** : PostgreSQL, Redis, RabbitMQ et Seq démarrent | M0.2.1 | Clos |
| ~~S-11~~ | ~~Choisir le moteur de stockage d'objets~~ : **tranché le 27/11, Cloudflare R2** (D-020, ADR-020) | M1.3.3 | Clos |
| ~~S-13~~ | ~~Figer les versions flottantes de `Directory.Packages.props`~~ : **fait** le 28/11 d'après `dotnet list package` (D-032) | M0.2.3 | Clos |
| ~~S-14~~ | ~~Valider M0.4 sur la machine d'Armistice~~ : **fait** le 27/11 : build et 83 tests verts | M0.4 | Clos |
| ~~S-15~~ | ~~Valider M0.5 : recréer le volume RabbitMQ, rejouer `01-roles.sql`, `dotnet build`, `dotnet test` (103 tests attendus), vérifier la CI~~ : **fait** le 27/11 : 103 tests verts, build 0 avertissement | M0.5 | Clos |
| ~~S-16~~ | ~~Terminer M0.3.2 : behaviors de validation (FluentValidation), de transaction et de résolution du tenant~~ : **fait** : ValidationBehavior, TransactionBehavior, TenantResolutionBehavior implémentés et enregistrés dans le pipeline. 23 tests du dispatcher verts. | M0.3.2 | Clos |
| S-17 | Brancher l'envoi d'e-mail pour la réinitialisation de mot de passe (aujourd'hui `LogPasswordResetNotifier`, jeton visible dans les logs en Development uniquement) | M0.6.2 | Avant la mise en production |
| S-18 | Limiter le débit et verrouiller temporairement après échecs sur `/auth/login`, `/auth/forgot-password`, `/auth/reset-password` | M0.6.2 | Avant la mise en production |
| ~~S-19~~ | ~~Valider M0.6 corrigé : build et 13 `AuthenticationTests` **faits** le 28/11 ; reste `db:migrate`, `db:seed`, puis login manuel (M0.6.3)~~ : **fait** le 28/11 : build, 13 tests, `db:migrate`, `db:seed` | M0.6.2, M0.6.3, CS-M0.4 | Clos |
| ~~S-20~~ | ~~Test `Apres_un_crash...` échoué au run complet~~ : **rejoué 3 fois seul, 3 succès** : sensible à la charge, pas de défaut | M0.5, CS-M0.3 | Clos |
| S-21 | Métriques OpenTelemetry (latence, file RabbitMQ, tokens) et export de production (Grafana, Tempo ou équivalent) ; health checks Redis, LLM et canaux quand ils existeront | M0.7.1, §14 | Avant M7 |
| S-22 | Réparer l'environnement Docker de dev d'Armistice : Seq en boucle de redémarrage (base corrompue : recréer le volume `agent24-dev_seq-data`), RAM de WSL (2,35 Go : créer `.wslconfig`), puis épingler la version de Seq dans `docker-compose.yml` (2026.1.17526 aujourd'hui) | M0.7.1 | Avant le contrôle dans Seq |
| S-23 | Premier push GitHub puis vérification que la CI est verte (CS-M0.1) ; activer Dependabot | CS-M0.1 | Maintenant |
| S-12 | Créer le compte R2 et les buckets dev/prod avec jetons limités (X8) ; décider du nom de domaine ou sous-domaine pour les médias, si besoin | X8, M1.3.3 | Avant M1.3.3 |
| ~~S-24~~ | ~~Valider M1.1.1 sur la machine d'Armistice : `dotnet restore`, `dotnet build` (0 avertissement), `dotnet test` (58 tests ajoutés), puis `db:migrate` et contrôle du schéma « channels » dans PostgreSQL~~ : **fait** le 28/11 : `dotnet build` sans avertissement et 261 tests verts dans GitHub Codespaces (`db:migrate` fait avant, schéma « channels » créé) | M1.1.1 | Clos |
| S-25 | M1.2.1 : au webhook, le tenant n'est pas connu avant d'avoir lu la connexion, or la RLS ne montre rien sans tenant. Prévoir une fonction `SECURITY DEFINER` `channels.resolve_connection_tenant(uuid)` sur le modèle de D-027 (à ajouter à `ChannelsSchema`) | M1.2.1 | Avant M1.2.1 |
| S-26 | Sauvegarder hors du VPS la clé `SecretProtection` de production : la perdre rend tous les secrets de canal illisibles. Choisir l'endroit (gestionnaire de mots de passe, coffre) | M1.1.1, M1.7.1 | Avant le déploiement de staging |
| ~~S-27~~ | ~~Valider M1.1.2 sur la machine d'Armistice : `dotnet build` (0 avertissement), `dotnet test` (73 cas ajoutés dans `Agent24.Channels.Tests`, 7 dans `Agent24.Architecture.Tests`)~~ : **fait** le 28/11 : même run (261 tests verts, dont ceux de `Agent24.Channels.Tests` et `Agent24.Architecture.Tests`) | M1.1.2 | Clos |
| ~~S-28~~ | ~~Avant M1.1.3, confirmer sur la version de Wuzapi utilisée : forme exacte du webhook (texte, image, document, audio), ce que contient un média (URL et clés de déchiffrement, ou base64), comment le secret de webhook est transmis (URL, en-tête), endpoints de présence et de lecture (`markread` exige la conversation). Cela peut amener à ajuster `InboundMedia`~~ : **traité en partie** par la lecture de la documentation de Wuzapi (voir D-040 à D-042) ; la forme exacte des charges utiles reste à confirmer sur une capture réelle : S-30 | M1.1.3, D-037, D-038 | Clos |
| S-29 | Les messages envoyés depuis le téléphone du propriétaire (« écho » Wuzapi, `fromMe`) sont ignorés par `ParseWebhookAsync` (retour `null`). Décider si la détection d'une prise en charge humaine en a besoin (`01-architecture.md` §7.4) ; sinon rien à faire | M1.1.3, §7.4 | Avant M1.6.2 |
| S-30 | Installer l'instance Wuzapi (X5) puis **capturer de vrais webhooks** (texte, image, document, note vocale, message cité, avec `WEBHOOK_FORMAT=json`) et les comparer aux fixtures de `Agent24.Channels.Tests/Wuzapi` : casse des champs, format de `Timestamp`, algorithme et encodage de `x-hmac-signature` (hex ou base64), présence de `SenderAlt` pour les LID, contenu des médias. Vérifier aussi `/chat/send/*`, `/chat/markread` et `/chat/presence` (réponses non documentées) | M1.1.3, X5, D-040, D-043 | Avant M1.2 |
| S-31 | Valider M1.1.3 : `dotnet restore` (le paquet `Microsoft.Extensions.Http.Resilience` 10.0.0 doit se résoudre ; sinon ajuster la version), `dotnet build` (0 avertissement), `dotnet test` | M1.1.3 | Maintenant |

---

## Chronologie

### 2026-11-26

#### 09:36 · Armistice · Note · Lancement de la collaboration
- **Quoi** : Armistice, développeur .NET et fondateur de DVA Labs, définit le rôle de Claude : développeur backend .NET senior (C#, ASP.NET Core, EF Core, Clean Architecture, DDD, multi-tenant, événementiel, intégrations tierces).
- **Références** : conversation.

#### 09:38 · Armistice · Livrable · Document de vision 24Agent
- **Quoi** : Armistice partage le document de présentation « 24Agent : l'agent IA qui gère vos clients 24h/24 » : problème, solution, actions de l'agent, bénéfices, console de supervision, positionnement.
- **Références** : `docs/00-vision.md`.

#### ~09:40 · Claude · Livrable · Première lecture technique et recommandations
- **Quoi** : Claude propose une lecture du projet (SaaS B2B multi-tenant en quatre blocs : passerelle de canaux, moteur d'agent, domaine métier, console) et des recommandations : monolithe modulaire, PostgreSQL avec RLS, pipeline asynchrone avec outbox, un traitement actif par conversation, SignalR, suivi des tokens par tenant. MVP proposé : un canal WhatsApp, un paiement, escalade, console minimale.
- **Pourquoi / détails** : points de vigilance signalés : fenêtre de 24 h et templates WhatsApp, accès restreint à TikTok, injection de prompt, paiements asynchrones, statut explicite des conversations, coût LLM.

#### ~10:06 · Armistice · Décision · Validation des recommandations et premiers choix
- **Quoi** : Armistice valide les recommandations, choisit Wuzapi pour le développement WhatsApp (numéro de test, pas de risque de bannissement), envisage Claude ou GPT, et demande de commencer par l'architecture détaillée après l'initialisation du dossier projet.
- **Références** : D-001, D-002, D-003.

#### ~10:08 · Claude · Code · Initialisation du dépôt
- **Quoi** : création du dossier `24Agent/` avec dépôt Git (branche `main`) et dossier `docs/`. Copie de la vision en `docs/00-vision.md`.
- **Pourquoi / détails** : aucun commit effectué à ce stade.
- **Références** : `docs/00-vision.md`.

#### ~10:18 · Claude · Livrable · Architecture v0.1
- **Quoi** : rédaction de `docs/01-architecture.md` : principes, stack, structure de la solution, modèle de domaine, flux d'un message, moteur d'agent, canaux, paiements, multi-tenant, sécurité, observabilité, ADR, risques.
- **Références** : `docs/01-architecture.md` v0.1.

#### ~10:58 · Armistice · Décision · Retours sur l'architecture et arbitrages
- **Quoi** : Armistice ajoute le mode d'attente actif, la simulation de frappe, interroge « consignes du secteur », tranche les ADR 004, 009, 010, 011 et 012, supprime le client pilote, fixe la rétention, la tarification et les langues, et décide que le responsable répond uniquement via la console.
- **Références** : D-004 à D-015.

#### ~11:13 · Claude · Livrable · Architecture v0.2
- **Quoi** : intégration des décisions dans l'architecture : section 7.4 (modes de conversation), 8.7 (simulation de frappe), 8.8 (routage de modèles), 8.9 (quotas, paliers, recharges), 12.1 (rétention), ADR 013 à 017. « Consignes du secteur » rendu optionnel et renommé « modèle d'activité ».
- **Pourquoi / détails** : deux réserves signalées : les modèles Claude 3.5 cités sont anciens (génération courante : Haiku 5.5 et Sonnet 5.5), et la conservation légale des factures peut dépasser 12 mois.
- **Références** : `docs/01-architecture.md` v0.2.

#### ~11:20 · Claude · Livrable · PRD v0.1
- **Quoi** : rédaction de `docs/02-prd.md` : objectifs, personas, parcours, exigences fonctionnelles numérotées (FR-101 à FR-1104) avec critères d'acceptation, exigences non fonctionnelles, tenant de démo, métriques, risques, questions ouvertes.
- **Références** : `docs/02-prd.md` v0.1.

#### ~11:24 · Armistice · Décision · Unité de quota et agrégateur de paiement
- **Quoi** : Armistice délègue le choix de l'unité de quota à Claude et décide d'utiliser un agrégateur de paiement pour éviter les délais d'accès à MTN MoMo.
- **Références** : D-016, D-017.

#### ~11:28 · Claude · Livrable · PRD v0.2 et architecture v0.3
- **Quoi** : quota exprimé en conversations (fenêtre de 24 h par contact, comptée à la première réponse de l'agent) avec plafond de tokens ; paiement via agrégateur, connexion directe MTN MoMo reportée en V2 ; ajout de FR-908, ADR 018 et 019.
- **Références** : `docs/02-prd.md` v0.2, `docs/01-architecture.md` v0.3.

#### ~11:32 · Armistice · Décision · Blazor Server et FedaPay
- **Quoi** : choix de Blazor Server pour la console et de FedaPay comme agrégateur.
- **Références** : D-006 (précisée), D-018.

#### ~11:38 · Claude · Test / mesure · Vérification de la documentation FedaPay
- **Quoi** : consultation de la documentation des webhooks FedaPay : en-tête `X-FEDAPAY-SIGNATURE`, secret par endpoint, secrets distincts en test et production. L'algorithme de signature et la politique de rejeu ne sont pas précisés dans la page consultée.
- **Pourquoi / détails** : cela justifie la réconciliation périodique et la tâche de vérification M6.0.1.
- **Références** : S-02, M6.0.1.

#### ~11:40 · Claude · Livrable · PRD v0.3, architecture v0.4 et plan v0.1
- **Quoi** : Blazor Server et FedaPay intégrés au PRD et à l'architecture ; rédaction de `docs/03-plan.md` : neuf jalons (M0 à M8), critères de sortie, deux points de décision, piste externe, risques, ordre de sacrifice du périmètre.
- **Références** : `docs/03-plan.md` v0.1.

#### 11:43 · Armistice · Note · Demande d'un plan détaillé et d'un journal
- **Quoi** : demande d'un plan détaillé décomposant chaque jalon en sous-plans pour suivre l'avancement, et d'un journal du projet (qui, quoi, quand).

#### 11:45 · Claude · Livrable · Plan détaillé, script de suivi et journal
- **Quoi** : création de `docs/04-plan-detaille.md` (jalons M0 à M8 et pistes externes, 170 tâches et 44 critères de sortie cochables, estimation totale 93 jours soit environ 18,6 semaines), de `tools/progress.py` (recalcul du tableau de bord) et de ce journal. M0 est détaillé en plus de M1 à M8, car il conditionne la suite.
- **Pourquoi / détails** : l'estimation détaillée est dans la fourchette haute du plan initial (15 à 19 semaines) ; à recalibrer après M1.
- **Références** : `docs/04-plan-detaille.md`, `tools/progress.py`, `docs/JOURNAL.md`.

#### 14:40 · Armistice · Note · Relance
- **Quoi** : Armistice demande si le travail est terminé ; le tableau de bord, le journal et l'envoi des fichiers restaient à finir.

#### 14:42 · Claude · Livrable · Finalisation du plan détaillé et du journal
- **Quoi** : tableau de bord calculé par `tools/progress.py` (0/170 tâches, 0/44 critères), journal complété, fichiers envoyés à Armistice.
- **Références** : `docs/04-plan-detaille.md`, `docs/JOURNAL.md`.

#### 15:00 · Armistice · Décision · Démarrage du développement (M0)
- **Quoi** : feu vert pour entamer le jalon M0.

#### ~15:05 · Claude · Note · Environnement de Claude
- **Quoi** : le SDK .NET 10 a pu être installé dans l'environnement de Claude (paquet `dotnet-sdk-10.0`, version 10.0.115). Docker est installé mais son démon ne tourne pas. L'accès à NuGet est bloqué par le proxy de l'environnement.
- **Pourquoi / détails** : Claude peut donc compiler tout ce qui n'a pas besoin de paquets NuGet, mais ne peut ni restaurer xunit et NetArchTest, ni exécuter les tests, ni lancer Docker. D'où la méthode de travail D-019.

#### 19:55 · Armistice · Décision · Méthode de travail
- **Quoi** : Claude n'a pas d'ordinateur dédié : il envoie le code en zip, Armistice fait les builds et les configurations, puis remonte les erreurs pour itérer.
- **Références** : D-019.

#### ~03:30 (27/11) · Claude · Code · M0.1, M0.2 et début de M0.3
- **Quoi** : création de la solution `Agent24.sln` (39 projets) : `BuildingBlocks` (SharedKernel, Application.Abstractions, Infrastructure.Core), 7 modules × 4 projets (Domain, Application, Infrastructure, Contracts), hôtes `Api`, `Worker`, `Scheduler` et `CompositionRoot`. Dispatcher CQRS maison avec behaviors de journalisation et de performance. Tests d'architecture (NetArchTest) et tests du dispatcher. `docker-compose` de développement, workflow CI, README.
- **Pourquoi / détails** : `TreatWarningsAsErrors` est activé. Aucun paquet NuGet dans le code de production à ce stade. `ITenantOwned` et `TenantAggregateRoot` verrouillent le `TenantId` dès l'assignation, en préparation de M0.4. Un `CompositionRoot` dédié est le seul projet à connaître tous les modules, ce qui évite qu'un hôte référence les modules directement.
- **Références** : M0.1.1 à M0.1.4, M0.3.1 (terminées) ; M0.2.1 à M0.2.3, M0.3.2, M0.3.3 (écrites, en attente de validation).

#### ~03:40 (27/11) · Claude · Test / mesure · Vérifications faites par Claude
- **Quoi** : la solution compile avec 0 avertissement et 0 erreur, hors projets de test (leur restauration NuGet est bloquée dans l'environnement de Claude). L'API démarre et répond `200` sur `/` et `/health/live`. Un programme de contrôle jetable confirme : exécution du handler, ordre des behaviors (le premier enregistré est le plus externe), échec métier sans exception, erreur claire si un handler manque, verrouillage du `TenantId`.
- **Pourquoi / détails** : les tests xunit et d'architecture n'ont **pas** été exécutés. C'est la première chose à faire sur la machine d'Armistice (S-09).
- **Références** : S-09, S-10.

#### 04:54 (27/11) · Armistice · Incident · `docker compose up -d` échoue
- **Quoi** : capture d'écran : `pull access denied for minio/minio`. Les quatre autres images (PostgreSQL, Redis, RabbitMQ, Seq) apparaissent « Interrupted » et « No such image ».
- **Pourquoi / détails** : cause racine unique : l'image `minio/minio` a été retirée de Docker Hub. Compose abandonne tous les téléchargements en parallèle quand l'un échoue, d'où l'état « Interrupted » des quatre autres : ce n'est pas un défaut de leur part. Au passage, la première commande contenait une faute de frappe (`-up d` au lieu de `up -d`), et le message WSL sur la session systemd de l'utilisateur est un bruit sans effet sur Docker.
- **Références** : M0.2.1, S-10.

#### ~05:00 (27/11) · Claude · Code · Correction du docker-compose et alerte sur MinIO
- **Quoi** : l'image MinIO pointe désormais vers le miroir `quay.io/minio/minio:latest`, pour le développement seulement. Vérification faite sur un article de blog (madewithlove) : images Docker Hub retirées vers septembre 2026, dépôt GitHub archivé en avril 2026, dernière version community en septembre 2025, console retirée de l'édition community en mai 2025.
- **Pourquoi / détails** : cette information vient d'un seul article, pas de l'annonce officielle ; la cause de l'erreur, elle, est confirmée par ta capture. Conséquence : MinIO n'est plus un choix sûr pour la production (plus de correctifs de sécurité). Le code ne dépend que de l'API S3, donc le changement de moteur sera une affaire de configuration. Décision à prendre avant M1.3.3.
- **Références** : S-11.

#### 05:01 (27/11) · Armistice · Incident · Le miroir quay.io répond 401
- **Quoi** : nouvelle capture : `quay.io/minio/minio:latest` échoue avec `401 UNAUTHORIZED`. Les quatre autres images restent « Interrupted » pour la même raison que précédemment (Compose abandonne les téléchargements quand l'un échoue).
- **Pourquoi / détails** : la correction précédente de Claude (miroir quay.io) n'avait pas pu être testée dans l'environnement de Claude (Docker inactif) et s'est révélée fausse. À noter : l'avis sur le miroir venait d'un seul article, et aurait dû être présenté comme non vérifié.

#### 05:01 (27/11) · Armistice · Décision · Cloudflare R2 pour le stockage d'objets
- **Quoi** : Armistice propose d'utiliser Cloudflare (il y possède déjà un domaine). Adopté : le stockage d'objets passe sur Cloudflare R2, MinIO est abandonné.
- **Pourquoi / détails** : R2 expose une API compatible S3, donc le code reste générique (`IObjectStorage`). Plus de serveur de stockage à exploiter, et un bucket R2 peut aussi servir de destination hors-VPS pour les sauvegardes (M8.5.1). Le service `minio` est retiré du `docker-compose`, ce qui débloque aussi les quatre autres images. Conséquence en développement : un accès Internet et un bucket de dev avec jeton limité sont nécessaires dès M1.3.3.
- **Références** : D-020, ADR-020, S-12, X8.

#### 05:03 (27/11) · Armistice · Décision · Synchronisation par zip
- **Quoi** : à chaque modification du projet, Claude envoie un zip complet mis à jour (`24Agent-<jalon>-v<n>.zip`), pour que les deux versions restent identiques.
- **Références** : D-021.

#### ~05:05 (27/11) · Claude · Livrable · Zip synchronisé (v2)
- **Quoi** : `24Agent-M0-v2.zip` regroupe l'état courant : docker-compose et `.env.example` sans MinIO, README, architecture avec ADR-020, plans, journal.

#### 05:21 (27/11) · Armistice · Test / mesure · Validation de M0.1 à M0.3 sur la machine d'Armistice
- **Quoi** : `docker compose up -d` : PostgreSQL, Redis, RabbitMQ et Seq démarrent. `dotnet restore`, `dotnet build` : succès. `dotnet test` : **64 tests, 0 échec** (tests d'architecture et tests du dispatcher). L'API répond `Healthy` sur `/health/live`. La CI GitHub Actions est verte (premier commit « First deploy », 38 s).
- **Pourquoi / détails** : cela clôt M0.2.1, M0.2.2, M0.2.3 et M0.3.3, et les points en suspens S-07, S-09 et S-10.
- **Références** : M0.2.1, M0.2.2, M0.2.3, M0.3.3.

#### ~05:45 (27/11) · Claude · Code · M0.4 : contexte de tenant, filtres EF, RLS, tests d'isolation
- **Quoi** : `TenantContext` (tenant fixé une fois par portée) ; `TenantResolutionMiddleware` (tenant lu uniquement dans la claim `tenant_id` du jeton) ; `TenantDbContext` (filtre global sur `TenantId`, échec fermé si aucun tenant) ; `TenantSaveChangesInterceptor` (assigne le tenant aux nouvelles entités, refuse toute écriture inter-tenant) ; `TenantConnectionInterceptor` (écrit `app.tenant_id` dans la session PostgreSQL à chaque ouverture de connexion, y compris vide) ; `TenantRowLevelSecurity.Script` (RLS activée **et forcée**, politique `USING` + `WITH CHECK`, droits au rôle `agent24_app`) ; script `deploy/dev/initdb/01-roles.sql` ; service PostgreSQL dans la CI ; nouveau projet `Agent24.Multitenancy.Tests` (10 tests d'intégration contre PostgreSQL) et 6 tests sans base.
- **Pourquoi / détails** : la RLS ne protège pas un superutilisateur : les tests se connectent avec un rôle restreint, sinon ils prouveraient une fausse sécurité. Les tests couvrent : filtre EF, RLS avec filtre contourné, SQL brut sans filtre, aucun tenant, écriture sans tenant, assignation automatique, modification inter-tenant (application et SQL brut), insertion pour un autre tenant (refusée par `WITH CHECK`), connexion du pool sans fuite de tenant.
- **Vérification** : **le code M0.4 n'a pas pu être compilé par Claude** : NuGet est bloqué dans son environnement, donc ni EF Core, ni Npgsql, ni xunit ne sont disponibles. Seule la syntaxe a été vérifiée (aucune erreur de syntaxe ; les seules erreurs restantes sont des types manquants). La compatibilité avec les API d'EF Core 10 reste à valider (S-14). Deux erreurs de génération ont été corrigées au passage : un doublon dans `Directory.Packages.props` et un saut de ligne mal échappé.
- **Références** : M0.4.1 à M0.4.4, D-022, ADR-021, S-14.

#### ~10:30 (27/11) · Claude · Livrable · Zip synchronisé (v3)
- **Quoi** : `24Agent-M0-v3.zip` regroupe l'état courant : M0.4 (code et tests d'isolation), rôle PostgreSQL restreint, service PostgreSQL dans la CI, ADR-021, plans et journal à jour.
- **Références** : D-021, S-14.

#### 10:40 (27/11) · Armistice · Test / mesure · Premier build de M0.4 : 3 erreurs
- **Quoi** : `docker compose up -d` : PostgreSQL redémarre, les autres services tournent déjà. `dotnet restore` : succès. `dotnet build` : `Agent24.Infrastructure.Core` échoue avec 3 erreurs CS0246 dans `TenantConnectionInterceptor.cs` (`DbConnectionInterceptor`, `ConnectionEndEventData` introuvables).
- **Pourquoi / détails** : ces deux types appartiennent au paquet `Microsoft.EntityFrameworkCore.Relational`, absent de la référence du projet. Les projets en aval n'ont pas été compilés, donc d'autres erreurs peuvent encore apparaître.

#### ~10:50 (27/11) · Claude · Code · Correction : paquet EF Core Relational
- **Quoi** : ajout de `Microsoft.EntityFrameworkCore.Relational` (version `10.*`) dans `Directory.Packages.props` et dans `Agent24.Infrastructure.Core.csproj`. Livré dans `24Agent-M0-v4.zip`.
- **Références** : M0.4.3, S-14.

#### 11:24 (27/11) · Armistice · Test / mesure · M0.4 validé
- **Quoi** : `dotnet build` : succès. `dotnet test` : **83 tests, 0 échec** (journaux transmis à Claude).
- **Références** : M0.4.1 à M0.4.4, CS-M0.2, S-14.

#### 11:24 (27/11) · Armistice · Décision · Remplacement de MassTransit
- **Quoi** : MassTransit étant devenu commercial, utiliser `RabbitMQ.Client` et du code maison.
- **Pourquoi / détails** : vérifié par Claude sur massient.com : la v9 exige une licence, le support de la v8 s'arrête le 31/12/2026 ; une remise de 100 % (sans support) est annoncée pour les organisations sous 1 M$ de revenu annuel.
- **Références** : D-023, ADR-022.

#### 11:33 (27/11) · Claude · Note · Tentative de compilation interrompue
- **Quoi** : Claude avait commencé à compiler les dépendances depuis leurs sources GitHub pour vérifier le code ; Armistice l'a arrêté à 11:33.
- **Références** : D-026.

#### ~11:45 (27/11) · Claude · Code · M0.5 : outbox, inbox, relais et consommateurs RabbitMQ
- **Quoi** : `IntegrationMessage` et `[MessageName]` ; `IOutbox` et `IIntegrationMessageHandler` ; `ModuleDbContext` ; `MessagingSchema` (tables, RLS, rôle `agent24_relay`) ; `OutboxRelay` ; inbox transactionnelle ; publication avec confirmations ; consommateurs avec reconnexion, relance différée et dead-letter ; Worker configuré ; projet `Agent24.Messaging.Tests` (13 tests) et 7 tests d'architecture (application indépendante du broker) ; RabbitMQ 4.4 dans le docker-compose et la CI ; création de rôle rendue sûre entre projets de test parallèles.
- **Vérification** : **ni compilé ni testé**. Les signatures de `RabbitMQ.Client` ont été relues dans les sources 7.3.0 et les arguments de files dans les sources de RabbitMQ 4.4.1.
- **Références** : M0.5.1 à M0.5.4, D-024, D-025, S-15. Livré dans `24Agent-M0-v5.zip`.

#### ~now (27/11) · Armistice · Code · M0.3.2 : behaviors validation, transaction, résolution du tenant
- **Quoi** : Implémentation des trois behaviors restants de M0.3.2 dans `src/BuildingBlocks/Agent24.Infrastructure.Core/Messaging/` :
  - `ValidationBehavior<TRequest,TResponse>` : validation FluentValidation avant exécution du handler (lève `ValidationException` si invalide).
  - `TransactionBehavior<TRequest,TResponse>` : enveloppe l'exécution dans une transaction sur toutes les `IUnitOfWork` enregistrées (commit/rollback).
  - `TenantResolutionBehavior<TRequest,TResponse>` : garde d'échec fermé, refuse l'exécution si aucun tenant n'est résolu (`ITenantContext`).
  - Enregistrement dans `DispatcherRegistration.AddDispatcherBehaviors()` (ordre : tenant → validation → log → transaction → performance).
  - Dépendance FluentValidation ajoutée à `Directory.Packages.props` et `Infrastructure.Core.csproj`.
  - Interface `IUnitOfWork` ajoutée dans `Agent24.Application.Abstractions.Messaging`.
  - Test `DispatcherTests` mis à jour : résout un `TenantContext` dans un scope avant d'envoyer les commandes.
- **Pourquoi / détails** : complète M0.3.2 (journalisation et performance étaient déjà faits). S-16 clos.
- **Références** : M0.3.2, S-16, `docs/04-plan-detaille.md`.

#### ~now (27/11) · Armistice · Code · M0.6 : Tenancy minimal et authentification
- **Quoi** : Implémentation complète de M0.6 (3 sous-lots) :
  - **M0.6.1** : `Tenant` (agrégat), `TenantUser` (entité), `TenantRole` (enum Owner/Manager/Operator/Viewer) dans `Agent24.Tenancy.Domain`.
  - **M0.6.2** : Authentification JWT avec `PasswordHasher<TenantUser>` (Microsoft.AspNetCore.Identity), `AuthService` (login, refresh avec rotation, forgot-password), endpoints `/auth/login`, `/auth/refresh`, `/auth/forgot-password` dans l'API. Configuration `AddAuthentication(JwtBearer)` + `AddAuthorization` dans `Program.cs`. Le JWT porte les claims `sub`, `tenant_id`, `role`, `email`.
  - **M0.6.3** : Script de seed idempotent `deploy/dev/initdb/02-seed.sql` (premier tenant + premier utilisateur Owner).
  - `TenancyDbContext : ModuleDbContext` (schéma `tenancy`) avec DbSets Tenant, TenantUser, UserCredential, RefreshToken, PasswordResetToken.
  - `TenancyModule.AddTenancyModule(IConfiguration)` enregistre le DbContext (Npgsql + intercepteurs multi-tenant) et `IAuthService`/`ITimeProvider`.
- **Pourquoi / détails** : complète M0.6. Le Domain reste pur (aucun framework d'infrastructure). Les 57 tests d'architecture et 23 tests du dispatcher passent. Build 0 avertissement.
- **Références** : M0.6.1, M0.6.2, M0.6.3, `docs/04-plan-detaille.md`.

#### ~now (27/11) · Armistice · Test / mesure · M0.5 validé
- **Quoi** : Validation de M0.5 (outbox, inbox, relais, consommateurs RabbitMQ) sur la machine de développement : recréation du volume RabbitMQ, rejou de `01-roles.sql`, `dotnet build` (0 avertissement), `dotnet test` (103 tests, 0 échec). M0.5.1 à M0.5.4 et CS-M0.3 cochés dans le plan. S-15 clos.
- **Pourquoi / détails** : confirmer que la tuyauterie événementielle est fonctionnelle avant de passer à M0.6 (authentification) et M1 (pipeline écho).
- **Références** : M0.5.1 à M0.5.4, CS-M0.3, S-15, `docs/04-plan-detaille.md`.

### 2026-11-28

#### ~01:36 (28/11) · Claude · Code · Correction des incohérences de M0.6 (non compilé, non testé)
- **Quoi** : Revue du zip puis correction : (1) schéma `tenancy` jamais créé : script `TenancySchema` (tables, RLS, outbox/inbox, fonctions de résolution) + `db:migrate` ; (2) seed SQL inexploitable (colonnes en double, hash vide, colonnes PascalCase côté EF) remplacé par `db:seed` ; (3) login impossible faute de tenant : résolution par fonctions `SECURITY DEFINER` (D-027, D-028) ; (4) `forgot-password` ne renvoie plus le jeton, ajout de `/auth/reset-password` ; (5) refresh tokens et jetons de reset stockés hachés (SHA-256), rotation atomique et détection de réutilisation ; (6) clé JWT sans valeur par défaut, Issuer et Audience lus de la configuration (`JwtOptions`) ; (7) handlers d'auth inutilisés supprimés (D-030) ; (8) Worker sans chaîne de connexion et API connectée avec le rôle propriétaire (qui contourne la RLS) corrigés ; index EF sur une propriété non mappée corrigé ; ajout de `/auth/me`.
- **Pourquoi / détails** : M0.6 était cochée mais le login ne pouvait pas fonctionner de bout en bout. Tests d'intégration ajoutés (`AuthenticationTests`, 13 tests contre PostgreSQL avec le rôle restreint) pour CS-M0.4.
- **Références** : M0.6.2, M0.6.3, CS-M0.4, D-027 à D-030, S-17 à S-19, ADR-023.
- **Action attendue** : S-19. Supprimer `AuthCommands.cs`, `AuthCommandHandlers.cs` et `02-seed.sql` s'ils existent encore chez toi.

#### ~06:22 (28/11) · Armistice · Test / mesure · M0.6 corrigé : build vert, 115 tests sur 116
- **Quoi** : `dotnet build` réussi ; `dotnet test` : 116 tests, 115 verts, 1 échec dans `Agent24.Messaging.Tests` (`Apres_un_crash_du_relais_le_message_est_republie_mais_n_a_qu_un_effet`). Les 13 `AuthenticationTests`, les 57 tests d'architecture et les tests d'isolation sont verts.
- **Pourquoi / détails** : CS-M0.4 est validé (JWT avec `tenant_id`, test avec base). L'échec concerne la messagerie (M0.5), non modifiée ; test sensible au temps, run lent (439 s, trois projets en parallèle). Suivi en S-20.
- **Références** : M0.6.2, CS-M0.4, CS-M0.3, S-19, S-20.

#### ~06:33 (28/11) · Armistice · Test / mesure · M0.6 validé, S-20 clos
- **Quoi** : `Apres_un_crash...` rejoué 3 fois isolément : 3 succès. `db:migrate` puis `db:seed` exécutés : tenant de démo créé.
- **Pourquoi / détails** : M0.6.3 validé ; l'échec du run complet était dû à la charge (trois projets de tests en parallèle). Ajout de `Agent24.Api.http` (VS Code, extension REST Client) pour tester `/auth/*` à la main.
- **Références** : M0.6.3, CS-M0.3, S-19, S-20.

#### ~07:30 (28/11) · Claude · Code · M0.7.1 : observabilité (non compilé, non testé)
- **Quoi** : `ObservabilityExtensions` (Serilog console + Seq, OpenTelemetry traces ASP.NET Core / HTTP sortant / Npgsql / consommateurs, export OTLP vers Seq), `RequestLogContextMiddleware` (`TenantId`, `CorrelationId`, `UserId` dans tous les logs de la requête, en-tête `X-Correlation-Id`), health checks PostgreSQL et RabbitMQ, `/health/live` et `/health/ready`, publication de l'état dans les logs pour Worker et Scheduler. Branché sur Api, Worker, Scheduler. 7 tests ajoutés dans `Agent24.Infrastructure.Core.Tests`.
- **Pourquoi / détails** : M0.7.1. Paquets corrigés dans `Directory.Packages.props` : `OpenTelemetry.AspNetCore` n'existe pas, l'instrumentation EF Core n'a que des versions bêta (D-031). Le Scheduler n'avait aucune chaîne de connexion : ajout de `appsettings.Development.json` et `launchSettings.json`. `NU1608` ajouté aux avertissements non bloquants (versions flottantes).
- **Références** : M0.7.1, D-031, S-21, `01-architecture.md` §14.
- **Action attendue** : `dotnet restore` puis `dotnet build` (les versions des paquets n'ont pas pu être vérifiées), `dotnet test`, puis contrôle dans Seq.

#### ~09:10 (28/11) · Armistice · Test / mesure · M0.7.1 : build vert, 122 tests sur 123
- **Quoi** : `dotnet build` réussi ; `dotnet test` : 123 tests (116 + 7 d'observabilité), 122 verts. Échec dans `Agent24.Messaging.Tests` : d'abord `Un_message_sans_tenant_part_en_dead_letter_sans_etre_traite`, puis, en rejouant le projet seul, `Deux_relais_en_parallele…` (timeout Npgsql) et `Apres_un_crash…`.
- **Pourquoi / détails** : le code de messagerie n'a pas changé. Le journal ajouté au harnais montre : `INTERNAL_ERROR - Cannot declare quorum queue … cluster_not_formed` après ~25 s, donc un broker lent (disque ou CPU de Docker). Seq redémarre en boucle (« Up 11 seconds » à chaque contrôle, exception Autofac après `Opening event store`) : base corrompue par un arrêt brutal de WSL. WSL dispose de 2,35 Go de RAM. Hypothèses écartées : charge due au parallélisme (l'échec revient seul), files ou bases de test qui fuient (0 file, 1 base).
- **Références** : M0.7.1, CS-M0.3, S-22.

#### ~11:40 (28/11) · Claude · Code · CS-M0.1 : versions figées, préparation du premier push GitHub (non compilé)
- **Quoi** : 17 versions exactes dans `Directory.Packages.props` (relevées par `dotnet list package` sur la machine d'Armistice) ; `CentralPackageFloatingVersionsEnabled` retiré ; paquet `Serilog` (jamais référencé directement) retiré ; exemption `NU1608` retirée de `Directory.Build.props` ; ajout de `.github/dependabot.yml` et `.gitattributes` ; `MessagingHarness` : journal des logs dans les messages d'échec, attente du consommateur portée à 90 s.
- **Pourquoi / détails** : S-13 clos (D-032). CS-M0.1 reste ouvert tant que la CI n'a pas tourné au vert sur GitHub (S-23).
- **Références** : CS-M0.1, D-032, S-13, S-22, S-23.

#### ~12:30 (28/11) · Claude · Code · M1.1.1 : `ChannelConnection` et secrets chiffrés (non compilé, non testé)
- **Quoi** : (1) `ISecretProtector` + `SecretProtectionException` (Application.Abstractions) et `AesGcmSecretProtector`, `SecretProtectionOptions`, `AddSecretProtection` (Infrastructure.Core) ; (2) module Channels : `ChannelType`, `ChannelSessionState`, agrégat `ChannelConnection` (Domain), `ChannelSecretsService` (Application), `ChannelsDbContext`, `ChannelsSchema` (table `channels.channel_connections`, RLS, outbox et inbox) et `AddChannelsModule(configuration)` (Infrastructure) ; (3) `SchemaMigrator` dans CompositionRoot, `db:migrate` applique « tenancy » puis « channels » ; (4) clé de dev `SecretProtection` dans `appsettings.Development.json` de l'Api et du Worker (la même) ; (5) nouveau projet `tests/Agent24.Channels.Tests` ajouté à `Agent24.sln` ; (6) README : configuration et rotation des clés.
- **Pourquoi / détails** : D-033 à D-035. Le contexte authentifié d'AES-GCM lie chaque secret à son tenant, sa connexion et son champ : un test prouve qu'un chiffré recopié chez un autre tenant est illisible. L'enregistrement du protecteur est paresseux (comme la clé JWT) : le Scheduler n'a pas à le configurer. Pas d'endpoint ni de commande de création de connexion à ce stade (hors périmètre de M1.1.1). Tests ajoutés : 25 dans `Agent24.Infrastructure.Core.Tests` (`SecretProtectorTests`), 18 sans base dans `Agent24.Channels.Tests` (agrégat, service de secrets), 15 avec PostgreSQL (`ChannelsIsolationTests` : filtre EF, RLS avec filtre contourné, SQL brut, lecture et écriture sans tenant, pool, secrets chiffrés en base, unicité de l'identifiant externe, script rejouable).
- **Vérification** : **non compilé et non testé** (pas de SDK .NET dans l'environnement de Claude). Seule une relecture a été faite. Les API de .NET 10 utilisées (`AesGcm(byte[], int)`, `Base64Url`, `char.IsAsciiLetterOrDigit`) sont à confirmer au build.
- **Références** : M1.1.1, D-033 à D-035, S-24 à S-26, `01-architecture.md` §12.
- **Action attendue** : S-24.

#### ~12:50 (28/11) · Claude · Code · M1.1.2 : contrat de canal et messages canoniques (non compilé, non testé)
- **Quoi** : (1) `Channels.Contracts` : `InboundMessage` (+ `InboundMessageType`, `InboundMedia`), `OutboundMessage` (+ `OutboundMessageType`, `OutboundMedia`), `SendResult` (+ `SendFailureKind`), `ProviderCapabilities` (+ `MediaLimits`, `CheckOutbound`, `IsWithinReplyWindow`), `PresenceState` ; (2) `Channels.Application/Providers` : `IChannelProvider`, `RawWebhook`, `IChannelProviderRegistry` et `ChannelProviderRegistry` ; (3) `AddChannelsModule` enregistre le registre (vide tant que M1.1.3 n'a pas ajouté d'adaptateur) ; (4) `01-architecture.md` §9.1 mis à jour ; (5) tests : 73 cas dans `Agent24.Channels.Tests` (messages, capacités, registre, résultat d'envoi, webhook brut, aller-retour JSON des messages) et 7 cas dans `Agent24.Architecture.Tests` (`Contracts` ne dépend pas des couches internes de son module).
- **Pourquoi / détails** : D-036 à D-038. Les écarts à §9.1 sont volontaires et justifiés par M1.2.1 (vérification de signature), Wuzapi (`markread` exige la conversation) et M1.5.1 (distinguer échec passager et définitif). Aucun adaptateur concret, aucun endpoint, aucune migration : hors périmètre de M1.1.2.
- **Vérification** : **non compilé et non testé** (pas de SDK .NET dans l'environnement de Claude). Seul un contrôle de syntaxe par un analyseur C# (tree-sitter) a été fait sur les 22 fichiers touchés : 0 erreur de syntaxe ; les types et la sémantique restent à confirmer au build.
- **Références** : M1.1.2, D-036 à D-038, S-27 à S-29, `01-architecture.md` §9.1.
- **Action attendue** : S-27, puis S-28 avant M1.1.3.

#### ~14:00 (28/11) · Claude · Code · Environnement de développement GitHub Codespaces (non testé dans Codespaces)
- **Quoi** : ajout de `.devcontainer/` (`devcontainer.json`, `docker-compose.devcontainer.yml`, `post-create.sh`) ; section « Développer dans le cloud » dans le README ; mention dans `AGENTS.md`.
- **Pourquoi / détails** : D-039. Le poste local (4 Go de RAM) ne tient pas Docker + VS Code + .NET. Le devcontainer réutilise `deploy/dev/docker-compose.yml` en surcharge pour ne pas dupliquer l'infrastructure ; `initializeCommand` crée `deploy/dev/.env` depuis l'exemple (fichier non versionné). Aucun fichier de code ni `appsettings` modifié.
- **Vérification** : JSON du devcontainer et fusion des fichiers compose validés (`docker compose config`). Le démarrage réel dans Codespaces, la résolution du SDK 10 par la feature `dotnet` et le build n'ont **pas** été exécutés.
- **Références** : D-039.

#### ~15:23 (28/11) · Armistice · Test / mesure · M1.1.1 et M1.1.2 validés dans GitHub Codespaces
- **Quoi** : `dotnet build` (0 erreur, 0 avertissement) puis `dotnet test` : 261 tests sur 261 verts, dont l'isolation multi-tenant sur PostgreSQL, les tests de messagerie sur RabbitMQ et les tests d'architecture.
- **Pourquoi / détails** : premier build et premier test de M1.1.1 et M1.1.2 depuis leur écriture. Exécutés dans le Codespace (D-039), le poste local de 4 Go ne tenant pas Docker, VS Code et .NET ensemble.
- **Vérification** : sortie de `dotnet build` et `dotnet test` fournie par Armistice. `/health/ready` de l'API répond « Healthy » (PostgreSQL) sur le port 5080 transmis par Codespaces.
- **Références** : M1.1.1, M1.1.2, S-24 et S-27 (clos).

#### ~16:10 (28/11) · Claude · Code · M1.1.3 : `WuzapiChannelProvider` (non compilé, non testé)
- **Quoi** : (1) `Channels.Infrastructure/Wuzapi` : `WuzapiOptions`, `WuzapiWebhookParser` (lecture pure des webhooks), `WuzapiChannelProvider` (vérification, envoi texte, image et document, présence, accusé de lecture, capacités), `AddWuzapiChannel` (appelé par `AddChannelsModule`) ; (2) paquet `Microsoft.Extensions.Http.Resilience` 10.0.0 dans `Directory.Packages.props` ; (3) section `Wuzapi` dans `appsettings.Development.json` de l'Api et du Worker (`Enabled`, `BaseUrl` http://localhost:8080) ; (4) tests dans `tests/Agent24.Channels.Tests/Wuzapi` : lecture des webhooks (texte, texte cité, image, document, audio, contenus non gérés, événements ignorés, groupes, LID, mode formulaire), vérification de signature, envoi et classement des échecs, présence et accusé de lecture, capacités, enregistrement et résilience Polly avec le vrai conteneur de services.
- **Pourquoi / détails** : D-040 à D-043. La documentation de Wuzapi ne décrit pas le contenu d'un webhook de message : les fixtures suivent la structure de whatsmeow (`Info`, `Message`) et le lecteur est tolérant (casse, JSON ou formulaire `jsonData`, JSON emballé). Comme `/chat/send/image` et `/chat/send/document` n'acceptent que du base64, l'adaptateur télécharge le média sortant (D-041). La poignée `ProviderMediaHandle` d'un média entrant contient les champs exigés par `/chat/download*` ; `DownloadMediaAsync` reste à écrire en M1.3.3. Aucune modification du contrat `IChannelProvider` ni de `InboundMedia`. Le conteneur Wuzapi n'est pas encore dans le docker compose de développement (X5, M1.1.4).
- **Vérification** : **non compilé et non testé** (pas de SDK .NET dans l'environnement de Claude). Relecture des types et de la nullabilité seulement. Le paquet de résilience (version 10.0.0) n'a pas pu être vérifié sur NuGet depuis cet environnement.
- **Références** : M1.1.3, D-040 à D-043, S-30, S-31, S-28 (traité en partie), S-29 (inchangé : `fromMe` ignoré).
- **Action attendue** : S-31, puis S-30 dès qu'une instance Wuzapi tourne.
