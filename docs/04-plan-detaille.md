# 24Agent : Plan détaillé et suivi d'avancement

*24Agent by DVA Labs* · Version 0.1 · Créé le 26 novembre 2026 · Dernière mise à jour : 27 novembre 2026

Ce document décline `03-plan.md` en **sous-lots et tâches cochables**, jalon par jalon. C'est l'outil de suivi : on coche au fil de l'eau, le tableau de bord se recalcule, et chaque fait notable est consigné dans `JOURNAL.md`.

> Le plan demandait un détail « à partir de M1 ». **M0 est aussi détaillé ici**, car il conditionne tout le reste et doit être suivi comme les autres.

---

## Comment tenir ce document à jour

1. **Cocher une tâche** (`- [ ]` → `- [x]`) quand elle respecte la définition de « terminé » (§ « Définition de terminé » de `03-plan.md`).
2. **Marquer l'état intermédiaire** en fin de ligne : `🟦` en cours, `⛔` bloqué (avec la raison dans le journal), `⏭` reporté.
3. **Recalculer le tableau de bord** : `python3 tools/progress.py` (met à jour le bloc ci-dessous, sans toucher au reste).
4. **Consigner** dans `JOURNAL.md` : qui, quoi, quand, pour toute tâche terminée, décision, blocage ou changement de plan.
5. **Ne jamais supprimer** une tâche abandonnée : la marquer `⏭` et expliquer dans le journal.
6. Un jalon est **clos** quand toutes ses tâches **et** tous ses critères de sortie (`CS-…`) sont cochés.

Légende : ⬜ à faire · 🟦 en cours · ✅ terminé · ⛔ bloqué · ⏭ reporté. Les estimations sont en jours de développement à temps plein, à recalibrer après M1.

---

## Tableau de bord

<!-- DASHBOARD:START -->
| Jalon | Intitulé | Statut | Tâches | Critères de sortie | Estimation |
|---|---|---|---|---|---|
| **Ext.** | Pistes externes | ⬜ À faire | 0/8 | n/a | 0 j |
| **M0** | Fondations | 🟦 En cours | 21/22 | 3/4 | 7 j |
| **M1** | Pipeline écho | ⬜ À faire | 0/20 | 0/6 | 9,5 j |
| **M2** | Catalogue, base de connaissance et console | ⬜ À faire | 0/15 | 0/4 | 9,5 j |
| **M3** | Agent qui répond | ⬜ À faire | 0/25 | 0/4 | 13,5 j |
| **M4** | Escalade et mode d'attente | ⬜ À faire | 0/19 | 0/4 | 10 j |
| **M5** | Commandes, devis et factures | ⬜ À faire | 0/16 | 0/4 | 10,5 j |
| **M6** | Paiements FedaPay | ⬜ À faire | 0/15 | 0/4 | 10,5 j |
| **M7** | Usage, paliers, quotas et administration | ⬜ À faire | 0/12 | 0/4 | 8,5 j |
| **M8** | Durcissement et mise en production | ⬜ À faire | 0/19 | 0/10 | 14 j |
| **Total** |  | **11 %** | **21/171** | **3/44** | **93 j** (≈ 18,6 sem.) |
<!-- DASHBOARD:END -->

---

## Pistes externes (en parallèle, à lancer maintenant)

**Estimation** : 0 j (démarches, hors développement)

- [ ] **X1** Lancer la vérification Meta Business et la demande d'accès à la WhatsApp Cloud API. *Nécessaire pour M8.*
- [ ] **X2** Ouvrir un compte FedaPay (test puis production), récupérer les clés API et le secret de webhook. *Nécessaire pour M6.*
- [ ] **X3** Obtenir une clé d'API Anthropic, fixer un budget et vérifier les limites de débit. *Nécessaire pour M3.*
- [ ] **X4** Commander le VPS Linux, durcir (SSH par clés, pare-feu), réserver le domaine, configurer le DNS. *Nécessaire pour M1 (staging).*
- [ ] **X5** Préparer le numéro WhatsApp de test dédié et installer une instance Wuzapi. *Nécessaire pour M1.*
- [ ] **X6** Cadrer le cadre légal de facturation du pays de lancement : numérotation, mentions, TVA, durée de conservation des factures. *Nécessaire avant M5.*
- [ ] **X8** Cloudflare : créer le compte R2, un bucket de **dev** et un bucket de **production** distincts, un jeton d'API limité à chaque bucket (lecture/écriture), et noter l'identifiant de compte. *Nécessaire pour M1.3.3.*
- [ ] **X7** Rassembler les tarifs réels (LLM, VPS, FedaPay, WhatsApp) pour fixer les paliers. *Nécessaire pour M7.*

---

## M0. Fondations

**Objectif** : un socle sain, avec l'isolation multi-tenant prouvée avant d'y mettre des données.
**Estimation** : 7 j · **Début** : — · **Fin** : — · **Dépend de** : rien

### M0.1 Solution et structure *(1 j)*
- [x] **M0.1.1** Créer `Agent24.sln`, dossiers `src/`, `tests/`, `deploy/`, `.gitignore`, `.editorconfig`, `Directory.Build.props` (nullable, analyseurs, avertissements bloquants), `global.json` (.NET 10).
- [x] **M0.1.2** `BuildingBlocks` : `SharedKernel` (Entity, AggregateRoot, ValueObject, IDomainEvent, Result), `Application.Abstractions` (ICommand, IQuery, ITenantContext), `Infrastructure.Core`.
- [x] **M0.1.3** Squelettes compilables des modules (Tenancy, Channels, Conversations, Agent, Catalog, Orders, Payments), chacun avec Domain, Application, Infrastructure, Contracts.
- [x] **M0.1.4** Hôtes `Api`, `Worker`, `Scheduler` avec composition root et endpoints de santé.

### M0.2 Infrastructure locale et CI *(1 j)*
- [x] **M0.2.1** `docker-compose` de développement : PostgreSQL, Redis, RabbitMQ, Seq ; README de démarrage (stockage d'objets : Cloudflare R2, pas de service local).
- [x] **M0.2.2** Pipeline CI : build, tests, analyse des vulnérabilités des dépendances (outil de CI à choisir).
- [x] **M0.2.3** Tests d'architecture `NetArchTest` : règles de dépendance entre couches et entre modules.

### M0.3 CQRS maison *(1 j)*
- [x] **M0.3.1** Dispatcher de commandes et requêtes, enregistrement des handlers par scan d'assemblies.
- [x] **M0.3.2** Behaviors : validation (FluentValidation), journalisation, transaction, résolution du tenant, mesure de performance. ✅ *Validé : 23 tests du dispatcher verts, build 0 avertissement (M0.3.2 clos, S-16 clos).*
- [x] **M0.3.3** Tests unitaires du dispatcher et de l'ordre des behaviors.

### M0.4 Multi-tenant *(1,5 j)*
- [x] **M0.4.1** `ITenantContext` et sa résolution (claim JWT, enveloppe de message, scope de job).
- [x] **M0.4.2** Filtres globaux EF Core et intercepteur `SaveChanges` qui renseigne et verrouille `TenantId`.
- [x] **M0.4.3** Row-Level Security PostgreSQL : rôle applicatif non propriétaire, politiques, `set_config` par transaction.
- [x] **M0.4.4** Suite de tests d'isolation contre PostgreSQL (docker-compose, rôle applicatif restreint, base jetable), y compris requêtes qui contournent le filtre EF.

### M0.5 Outbox, inbox et messaging *(1 j)*
- [x] **M0.5.1** Transport RabbitMQ avec `RabbitMQ.Client` (ADR-022, remplace MassTransit) : topologie, publication confirmée, consommateurs, reconnexion, enveloppe portant le tenant et la corrélation. ✅ *Validé le 27/11 : 103 tests verts, build 0 avertissement (S-15 clos).*
- [x] **M0.5.2** Outbox transactionnelle et relais de publication. ✅ *Validé le 27/11 : 103 tests verts, build 0 avertissement (S-15 clos).*
- [x] **M0.5.3** Inbox : idempotence côté consommateur. ✅ *Validé le 27/11 : 103 tests verts, build 0 avertissement (S-15 clos).*
- [x] **M0.5.4** Test de crash du relais : l'événement est republié et n'a qu'un seul effet. ✅ *Validé le 27/11 : 103 tests verts, build 0 avertissement (S-15 clos).*

### M0.6 Tenancy minimal et authentification *(1 j)*
- [x] **M0.6.1** Modèle `Tenant`, `TenantUser`, rôles (`Owner`, `Manager`, `Operator`, `Viewer`). ✅ *Validé : build 0 avertissement, 57 tests d'architecture verts.*
- [x] **M0.6.2** ASP.NET Core Identity + JWT portant `tenant_id` ; login, refresh, mot de passe oublié. ✅ *Réécrit le 28/11 : build 0 erreur, 13 tests `AuthenticationTests` verts contre PostgreSQL (rôle restreint, RLS active).*
- [x] **M0.6.3** Jeu de données initial (premier tenant et premier utilisateur) par commande. ✅ *Validé le 28/11 : `db:migrate` puis `db:seed` (tenant de démo créé). Remplace `02-seed.sql`.*

### M0.7 Observabilité de base *(0,5 j)*
- [ ] **M0.7.1** OpenTelemetry (traces), Serilog vers Seq, propriétés `TenantId` et `CorrelationId`, health checks. 🟦 *Livré le 28/11 (Api, Worker, Scheduler ; `/health/live`, `/health/ready`, en-tête `X-Correlation-Id`). Build et 7 tests d'observabilité verts le 28/11 ; reste le contrôle dans Seq (S-22 : Seq à recréer sur la machine d'Armistice).*

### Critères de sortie M0
- [ ] **CS-M0.1** La CI est verte ; les tests d'architecture échouent si un module référence l'interne d'un autre. 🟦 *Versions NuGet figées le 28/11 (D-032), workflow `ci.yml` et Dependabot en place ; reste à pousser sur GitHub et à voir la CI verte (S-23).*
- [x] **CS-M0.2** Un test prouve qu'une requête du tenant A ne lit jamais les données du tenant B, y compris en contournant le filtre EF.
- [x] **CS-M0.3** Un événement de l'outbox n'est jamais perdu et ne produit qu'un seul effet, même après crash simulé du relais. *(Reformulé le 27/11, validé : 103 tests verts, D-025 et S-15 clos.) Le 28/11, `Apres_un_crash...` a échoué une fois sous forte charge puis passé 3 fois sur 3 isolément (S-20 clos).*
- [x] **CS-M0.4** Un utilisateur se connecte et obtient un JWT portant son `tenant_id`. *(Validé le 28/11 par `AuthenticationTests`, avec base de données.)*

**Couvre** : FR-101, FR-102, FR-103 (hors MFA), FR-1001, FR-1006 (socle).

---

## M1. Pipeline écho

**Objectif** : prouver la fiabilité de la tuyauterie avant d'y brancher l'IA.
**Estimation** : 9,5 j · **Début** : — · **Fin** : — · **Dépend de** : M0, X4, X5

### M1.1 Canaux : modèle et adaptateur Wuzapi *(2 j)*
- [ ] **M1.1.1** Agrégat `ChannelConnection` ; secrets chiffrés (service de protection des secrets, AES-GCM) ; migrations du schéma `channels`. 🟦 *Code livré le 28/11 (`ChannelConnection`, `ISecretProtector` AES-256-GCM, `ChannelsSchema` avec RLS, `db:migrate`, 58 tests ajoutés dont 15 d'isolation et de schéma sur PostgreSQL) ; non compilé par Claude : build et tests à valider par Armistice (S-24).*
- [ ] **M1.1.2** Contrat `IChannelProvider`, `ProviderCapabilities`, `PresenceState`, messages canoniques `InboundMessage` et `OutboundMessage`. 🟦 *Code livré le 28/11 (types canoniques dans `Channels.Contracts`, `IChannelProvider`, `RawWebhook` et registre dans `Channels.Application`, D-036 à D-038, 73 cas de test et 7 d'architecture ajoutés) ; non compilé par Claude : build et tests à valider par Armistice (S-27).*
- [ ] **M1.1.3** `WuzapiChannelProvider` : lecture des webhooks (texte, image, document, audio), envoi texte, image et document, présence, accusé de lecture ; résilience Polly.
- [ ] **M1.1.4** Suivi de l'état de session Wuzapi (connecté, déconnecté) ; procédure de couplage documentée.

### M1.2 Webhook entrant *(1 j)*
- [ ] **M1.2.1** Endpoint `/webhooks/{provider}/{connectionId}` : vérification, résolution du tenant.
- [ ] **M1.2.2** Enregistrement du brut (`InboundWebhookLog`), publication de `ProcessInboundWebhook`, réponse `200` en moins d'une seconde.
- [ ] **M1.2.3** Tests : signature invalide, connexion inconnue, charge utile malformée.

### M1.3 Conversations : ingestion *(2 j)*
- [ ] **M1.3.1** Agrégats `Contact` (identités par canal), `Conversation` (mode `Agent` par défaut), `Message` ; migrations du schéma `conversations`.
- [ ] **M1.3.2** Handler de traitement : normalisation, **déduplication** (contrainte unique sur l'identifiant externe), création du contact, de la conversation et du message, événement `ConversationNeedsReply`.
- [ ] **M1.3.3** Téléchargement des médias entrants : stockage Cloudflare R2 préfixé par tenant (abstraction `IObjectStorage`, API S3), type et taille vérifiés.

### M1.4 Sérialisation et regroupement *(1,5 j)*
- [ ] **M1.4.1** Un seul traitement actif par conversation (verrou Redis avec renouvellement, ou partitionnement) ; choix consigné dans un ADR.
- [ ] **M1.4.2** Regroupement des messages rapprochés (debounce de 2 à 4 s, paramétrable).
- [ ] **M1.4.3** Annulation puis relance du traitement si un nouveau message arrive pendant la rédaction.

### M1.5 Envoi sortant et fiabilité *(1 j)*
- [ ] **M1.5.1** Consommateur `SendOutboundMessage` avec retries exponentiels et dead-letter, avec alerte.
- [ ] **M1.5.2** États de livraison (`Queued`, `Sent`, `Delivered`, `Read`, `Failed`) mis à jour par les accusés du fournisseur.

### M1.6 Simulation de frappe et agent écho *(1 j)*
- [ ] **M1.6.1** `TypingKeepAlive`, accusé de lecture, délai humanisé déduit du temps écoulé, découpage en bulles.
- [ ] **M1.6.2** Agent « écho » derrière une interface `IAgentRunner`, avec garde de mode réévaluée juste avant l'envoi.

### M1.7 Staging et recette *(1 j)*
- [ ] **M1.7.1** Déploiement de staging sur le VPS (Compose, reverse proxy TLS, Wuzapi).
- [ ] **M1.7.2** Squelette de `WhatsAppCloudChannelProvider` et classe de base de tests de contrat communs aux deux fournisseurs.
- [ ] **M1.7.3** Recette : scénarios des critères de sortie, test de charge simple à deux workers.

### Critères de sortie M1
- [ ] **CS-M1.1** Un message WhatsApp envoyé au numéro de test revient en écho en moins de 3 s.
- [ ] **CS-M1.2** Le même webhook rejoué 10 fois produit une seule réponse.
- [ ] **CS-M1.3** Trois messages envoyés en quelques secondes produisent une seule réponse.
- [ ] **CS-M1.4** Deux workers en parallèle ne traitent jamais la même conversation simultanément.
- [ ] **CS-M1.5** Un envoi en échec est retenté puis arrive en dead-letter avec alerte.
- [ ] **CS-M1.6** Le client voit « lu » puis « en train d'écrire » pendant le traitement.

**Décisions à trancher** : mécanisme de sérialisation (verrou Redis ou partitionnement) ; durée du debounce par défaut.
**Démo de fin de jalon** : envoyer plusieurs messages depuis WhatsApp au numéro de test et montrer l'écho, la déduplication et la frappe.
**Couvre** : FR-201, FR-203, FR-204 (réception), FR-205, FR-404, FR-405.

---

## M2. Catalogue, base de connaissance et console

**Objectif** : donner à l'agent des données réelles et au gérant une fenêtre sur l'activité.
**Estimation** : 9,5 j · **Début** : — · **Fin** : — · **Dépend de** : M1 (M3 n'attend que les tools de lecture de M2.1)

### M2.1 Catalogue et connaissance *(2 j)*
- [ ] **M2.1.1** Agrégats `Product` (variantes, prix, devise, stock, statut), `ProductMedia`, `KnowledgeEntry` ; migrations du schéma `catalog`.
- [ ] **M2.1.2** API CRUD produits et connaissance, envoi d'images vers Cloudflare R2 (URL signées).
- [ ] **M2.1.3** Recherche plein texte PostgreSQL sur produits et connaissance.
- [ ] **M2.1.4** Zones et frais de livraison (modèle simple, calculés par le code).

### M2.2 Import et export CSV *(1,5 j)*
- [ ] **M2.2.1** Import : validation, clé d'idempotence (SKU), rapport d'erreurs ligne par ligne.
- [ ] **M2.2.2** Export CSV ; test avec un fichier de 500 lignes.

### M2.3 Console Blazor Server : coque *(2 j)*
- [ ] **M2.3.1** Projet Blazor Server, authentification (JWT ou cookie), rôles, mise en page, navigation, interface en français.
- [ ] **M2.3.2** Mise en page responsive pour téléphone.
- [ ] **M2.3.3** Gestion de la reconnexion du circuit et de la reprise d'état ; test sur connexion lente.

### M2.4 Console : conversations en direct *(1,5 j)*
- [ ] **M2.4.1** Groupes SignalR par tenant et par conversation, diffusion des événements (nouveau message, changement de mode).
- [ ] **M2.4.2** Liste et détail des conversations, filtres et recherche, médias visibles.

### M2.5 Console : pages de gestion *(1,5 j)*
- [ ] **M2.5.1** Pages catalogue (avec import et export), base de connaissance.
- [ ] **M2.5.2** Pages contacts (fiche, tags, notes, consentement marketing), canaux (état de connexion), utilisateurs.

### M2.6 Tenant de démo *(1 j)*
- [ ] **M2.6.1** Script de remplissage reproductible : entreprise fictive, une trentaine de produits avec variantes et images, FAQ, politiques, utilisateurs de démo.
- [ ] **M2.6.2** Vérifier que le script recrée le tenant à l'identique.

### Critères de sortie M2
- [ ] **CS-M2.1** Le script crée le tenant de démo en une commande et le recrée à l'identique.
- [ ] **CS-M2.2** Un message WhatsApp apparaît dans la console sans rafraîchir la page.
- [ ] **CS-M2.3** L'import CSV de 500 lignes signale ses erreurs ligne par ligne et est idempotent.
- [ ] **CS-M2.4** Les écrans principaux sont utilisables sur un écran de téléphone.

**Décisions à trancher** : mode d'authentification de la console Blazor Server (cookie ou JWT) ; nom et univers de l'entreprise fictive de démo.
**Démo de fin de jalon** : créer le tenant de démo, importer un CSV, voir une conversation arriver en direct.
**Couvre** : FR-301, FR-302, FR-303, FR-305, FR-801 (initial), FR-802, FR-805, FR-806, FR-807, FR-1007 (enregistrement).

---

## M3. Agent qui répond *(point de décision n° 1)*

**Objectif** : l'agent répond correctement, en français, avec des données exactes, à un coût connu.
**Estimation** : 13,5 j · **Début** : — · **Fin** : — · **Dépend de** : M1, M2.1, X3

### M3.1 Abstractions et client Claude *(1,5 j)*
- [ ] **M3.1.1** `ILlmClient`, `LlmRequest`, `LlmResponse` (texte, appels de tools, usage).
- [ ] **M3.1.2** Implémentation Anthropic : timeouts, retries, circuit breaker, prompt caching du bloc système.
- [ ] **M3.1.3** Identifiants de modèles et tarifs en configuration ; implémentation factice pour les tests.

### M3.2 Boucle d'exécution et `AgentRun` *(2 j)*
- [ ] **M3.2.1** Orchestrateur : boucle LLM + tools avec plafonds (itérations, temps, tokens) et réponse de repli.
- [ ] **M3.2.2** Persistance de `AgentRun` et `AgentStep` (modèle, tokens, coût, durée, `trace_id`).
- [ ] **M3.2.3** Annulation propre (nouveau message, prise de main) et traces OpenTelemetry.

### M3.3 Tools de lecture *(1,5 j)*
- [ ] **M3.3.1** `IAgentTool`, registre, validation des entrées par schéma, `ToolContext` fourni par le serveur.
- [ ] **M3.3.2** `search_catalog`, `get_knowledge`, `get_customer_profile`.
- [ ] **M3.3.3** `check_order_status` (version provisoire en attendant M5).

### M3.4 Prompts et contexte *(1,5 j)*
- [ ] **M3.4.1** `PromptTemplate` versionnés : consignes globales, modèle d'activité optionnel, consignes du tenant, mode de conversation.
- [ ] **M3.4.2** Assembleur de contexte ; contenu client isolé dans des blocs déclarés non fiables.
- [ ] **M3.4.3** Profil d'agent du tenant (ton, consignes, règles, remises autorisées) et écran de configuration dans la console.

### M3.5 Mémoire *(1 j)*
- [ ] **M3.5.1** Résumé glissant de conversation, borné en taille.
- [ ] **M3.5.2** Fiche contact (préférences, langue détectée, historique d'achat).

### M3.6 Routage de modèles et suivi d'usage *(1,5 j)*
- [ ] **M3.6.1** `IModelRouter` : règles déterministes, montée de Haiku vers Sonnet, stabilité pendant un parcours.
- [ ] **M3.6.2** `UsageRecord` par appel (tokens, coût estimé) et cumul par tenant.

### M3.7 Garde-fous *(1,5 j)*
- [ ] **M3.7.1** Validation de sortie : montants, fuite de consignes, données d'autres contacts.
- [ ] **M3.7.2** Limitation de débit par contact et par tenant.
- [ ] **M3.7.3** Réponse aux notes vocales, honnêteté sur la nature d'assistant automatisé, tests d'injection de prompt.

### M3.8 Bac à sable et activation *(1 j)*
- [ ] **M3.8.1** Bac à sable dans la console : conversation de test isolée des vraies conversations.
- [ ] **M3.8.2** Interrupteur d'activation et de pause de l'agent par tenant.

### M3.9 Jeu d'évaluation v1 et mesures *(2 j)*
- [ ] **M3.9.1** Format de scénario versionné et exécuteur en ligne de commande (LLM simulé et réel), rapport de résultats.
- [ ] **M3.9.2** Au moins 30 scénarios de lecture : prix, stock, FAQ, hors périmètre, anglais, français familier, injection, demande de remise.
- [ ] **M3.9.3** Mesure de la qualité, de la latence p90 et du coût par conversation, consignée dans le journal.
- [ ] **M3.9.4** Séance de décision n° 1 (go ou ajustements).

### Critères de sortie M3
- [ ] **CS-M3.1** Le jeu d'évaluation v1 atteint le seuil : ≥ 90 % de réponses correctes et dans le ton, 0 prix ou stock inventé, 0 fuite de consignes.
- [ ] **CS-M3.2** Latence p90 inférieure à 10 s sur le tenant de démo, simulation de frappe incluse.
- [ ] **CS-M3.3** Le coût moyen par conversation est mesuré et consigné.
- [ ] **CS-M3.4** Chaque réponse est explicable depuis son `AgentRun`.

**Décisions à trancher** : format des scénarios d'évaluation ; seuils définitifs de qualité ; choix des modèles exacts (génération courante) ; lien entre le résumé glissant et le coût.
**Démo de fin de jalon** : conversation WhatsApp sur le tenant de démo (prix, stock, FAQ, français familier, tentative d'injection), puis rapport d'évaluation.
**Couvre** : FR-104, FR-105, FR-106, FR-107, FR-204 (réponse), FR-401 à FR-403, FR-406 à FR-410, FR-901.

---

## M4. Escalade et mode d'attente

**Objectif** : aucun client laissé sans réponse ; un humain peut reprendre à tout moment.
**Estimation** : 10 j · **Début** : — · **Fin** : — · **Dépend de** : M3

### M4.1 Modes et transitions *(1,5 j)*
- [ ] **M4.1.1** Machine à états `Agent`, `Waiting`, `Human`, `Closed` avec concurrence optimiste sur la version de la conversation.
- [ ] **M4.1.2** Événements de domaine et d'intégration des changements de mode ; API correspondante.

### M4.2 Escalade *(1,5 j)*
- [ ] **M4.2.1** Tool `escalate_to_human` avec motif.
- [ ] **M4.2.2** Déclencheurs automatiques : demande explicite, colère, hors périmètre, échec de tool répété, faible confiance, litige ou remboursement.
- [ ] **M4.2.3** Message d'annonce unique au client, avec le délai réaliste selon les horaires du tenant.

### M4.3 Mode `Waiting` restreint *(2 j)*
- [ ] **M4.3.1** Jeu d'outils restreint en `Waiting` (lecture seulement par défaut).
- [ ] **M4.3.2** Prompt de mode : motif d'escalade, interdictions, consigne de recueillir des informations.
- [ ] **M4.3.3** Politique d'assouplissement par motif et par tenant.
- [ ] **M4.3.4** Anti-répétition de la phrase d'attente ; message hors horaires.

### M4.4 Dossier de transfert *(1 j)*
- [ ] **M4.4.1** Génération à l'escalade, mise à jour à chaque message client pendant l'attente.
- [ ] **M4.4.2** Affichage en tête de la conversation dans la console.

### M4.5 Prise de main *(1,5 j)*
- [ ] **M4.5.1** « Prendre la main » et « Rendre à l'agent » ; l'envoi d'un message depuis la console prend la main.
- [ ] **M4.5.2** Garde de mode juste avant l'envoi : réponse non envoyée et conservée en brouillon si un humain a pris la main.
- [ ] **M4.5.3** Annulation d'un `AgentRun` en cours à la prise de main.

### M4.6 Notifications et relances *(1,5 j)*
- [ ] **M4.6.1** Notifications console (badge, son), e-mail et push navigateur.
- [ ] **M4.6.2** Re-notification planifiée, second responsable éventuel.
- [ ] **M4.6.3** Métrique du délai de prise en charge, alerte au-dessus d'un seuil.

### M4.7 Console et évaluation v2 *(1 j)*
- [ ] **M4.7.1** File des conversations `Waiting` triée par ancienneté, avec motif et dossier de transfert.
- [ ] **M4.7.2** Scénarios d'évaluation v2 : escalade, client qui réécrit pendant l'attente, prise de main concurrente.

### Critères de sortie M4
- [ ] **CS-M4.1** Un client qui écrit 3 minutes après l'escalade reçoit une réponse utile, sans action sensible, sans phrase d'attente répétée.
- [ ] **CS-M4.2** Après « Prendre la main », plus aucun message automatique ne part, même si l'agent rédigeait.
- [ ] **CS-M4.3** La re-notification part à l'échéance et cesse dès la prise en main.
- [ ] **CS-M4.4** Le délai de prise en charge est visible dans le tableau de bord.

**Décisions à trancher** : délai par défaut avant re-notification ; politique d'assouplissement par défaut selon le motif (Q8) ; fournisseur d'e-mail (SMTP).
**Démo de fin de jalon** : escalade, client qui réécrit pendant l'attente, prise de main depuis la console.
**Couvre** : FR-501 à FR-510, FR-803, FR-804.

---

## M5. Commandes, devis et factures

**Objectif** : l'agent mène une vente jusqu'à la commande confirmée.
**Estimation** : 10,5 j · **Début** : — · **Fin** : — · **Dépend de** : M3, X6

### M5.1 Domaine Orders *(2 j)*
- [ ] **M5.1.1** Agrégat `Order`, `OrderLine`, valeur `Money`, adresse de livraison ; migrations du schéma `orders`.
- [ ] **M5.1.2** Statuts et transitions contrôlées (`Draft` à `Cancelled`), totaux calculés côté serveur.
- [ ] **M5.1.3** Tests du domaine, dont les transitions interdites.

### M5.2 Tools de commande *(2 j)*
- [ ] **M5.2.1** `create_or_update_order` : prix lus dans le catalogue, jamais fournis par le modèle.
- [ ] **M5.2.2** `generate_quote` et `confirm_order`.
- [ ] **M5.2.3** Règles de remise du tenant appliquées par le code ; frais de livraison calculés par le code.

### M5.3 Récapitulatif et confirmation *(1 j)*
- [ ] **M5.3.1** Envoi du récapitulatif, exigence d'un accord explicite avant `Confirmed`.
- [ ] **M5.3.2** Tests contre les confirmations implicites ou ambiguës.

### M5.4 Devis et factures PDF *(2,5 j)*
- [ ] **M5.4.1** Numérotation séquentielle par tenant, sans trou ni doublon, sous concurrence.
- [ ] **M5.4.2** Gabarit PDF, bibliothèque à choisir (vérifier la licence), informations légales configurables.
- [ ] **M5.4.3** Stockage R2 et envoi du document au client sur WhatsApp.

### M5.5 Stock *(1 j)*
- [ ] **M5.5.1** Décrément à la commande payée, alerte de rupture, produit indisponible à stock zéro.

### M5.6 Console commandes *(1 j)*
- [ ] **M5.6.1** Liste et détail, modification, annulation, marquage « livrée », journal d'audit.
- [ ] **M5.6.2** Notification du responsable à chaque commande.

### M5.7 Évaluation v3 et routage *(1 j)*
- [ ] **M5.7.1** Passage et maintien sur Sonnet pendant le parcours de commande.
- [ ] **M5.7.2** Scénarios v3 : commande complète, modification en cours, rupture, remise non autorisée, annulation.

### Critères de sortie M5
- [ ] **CS-M5.1** Une conversation WhatsApp conduit à une commande `Confirmed` sans intervention, au centime près.
- [ ] **CS-M5.2** Aucune commande confirmée sans accord explicite du client sur le jeu d'évaluation.
- [ ] **CS-M5.3** Deux commandes simultanées ne produisent ni doublon ni trou de numérotation.
- [ ] **CS-M5.4** Aucune transition d'état illégale n'est possible, depuis l'agent comme depuis la console.

**Décisions à trancher** : bibliothèque de génération de PDF (licence) ; format et mentions légales des documents (X6) ; politique de réservation de stock avant paiement.
**Démo de fin de jalon** : conversation complète jusqu'à la facture PDF reçue sur WhatsApp.
**Couvre** : FR-304, FR-601 à FR-606.

---

## M6. Paiements FedaPay *(point de décision n° 2)*

**Objectif** : le parcours complet « conversation → commande → paiement encaissé ».
**Estimation** : 10,5 j · **Début** : — · **Fin** : — · **Dépend de** : M5, X2

### M6.0 Vérifications préalables FedaPay *(0,5 j)*
- [ ] **M6.0.1** Confirmer l'algorithme de signature de `X-FEDAPAY-SIGNATURE`, la politique de rejeu des webhooks, le comportement du sandbox, les opérateurs couverts et les frais ; consigner le résultat dans un ADR.

### M6.1 Domaine Payments *(1,5 j)*
- [ ] **M6.1.1** `PaymentRequest` et sa machine à états, `PaymentEvent`, `PaymentProviderAccount` (clés chiffrées par tenant).
- [ ] **M6.1.2** Interface `IPaymentProvider` ; migrations du schéma `payments`.

### M6.2 Adaptateur FedaPay *(2 j)*
- [ ] **M6.2.1** Création de la transaction et du lien de paiement, montant lu depuis la commande.
- [ ] **M6.2.2** Lecture du statut, configuration sandbox et production, résilience Polly.

### M6.3 Webhook FedaPay *(1,5 j)*
- [ ] **M6.3.1** Endpoint, vérification de la signature, stockage du brut.
- [ ] **M6.3.2** Traitement idempotent, application de la machine à états.

### M6.4 Réconciliation et expiration *(1 j)*
- [ ] **M6.4.1** Job de réconciliation des paiements `Pending`.
- [ ] **M6.4.2** Expiration du lien, réémission d'un nouveau lien sur demande.

### M6.5 Tool et flux de conversation *(1,5 j)*
- [ ] **M6.5.1** `create_payment_link`.
- [ ] **M6.5.2** Annonce « paiement reçu » uniquement sur l'événement `PaymentSucceeded` ; commande `Paid`, stock, notification du responsable.

### M6.6 Console paiements *(1 j)*
- [ ] **M6.6.1** Liste et états des paiements ; configuration du compte FedaPay du tenant avec test de connexion.

### M6.7 Évaluation v4 et recette *(1,5 j)*
- [ ] **M6.7.1** Scénarios v4 : succès, échec, expiration, « j'ai payé » sans preuve, capture d'écran, double clic.
- [ ] **M6.7.2** Tests de chaos : webhook rejoué, webhook perdu rattrapé par la réconciliation.
- [ ] **M6.7.3** Séance de décision n° 2 (go ou changement d'agrégateur).

### Critères de sortie M6
- [ ] **CS-M6.1** Parcours complet sur WhatsApp (Wuzapi) avec le sandbox FedaPay : question, commande, lien, paiement, « paiement reçu », commande `Paid`.
- [ ] **CS-M6.2** Un même webhook reçu deux fois ne produit qu'un seul effet.
- [ ] **CS-M6.3** Un webhook perdu est rattrapé par la réconciliation dans le délai défini.
- [ ] **CS-M6.4** Un client qui affirme avoir payé ne change pas le statut.

**Décisions à trancher** : délai de réconciliation et durée de validité des liens ; politique de remboursement (hors MVP ou manuelle).
**Démo de fin de jalon** : de la question au paiement sandbox, en direct sur WhatsApp.
**Couvre** : FR-701 à FR-707.

---

## M7. Usage, paliers, quotas et administration

**Objectif** : protéger la marge et permettre de piloter les tenants.
**Estimation** : 8,5 j · **Début** : — · **Fin** : — · **Dépend de** : M4, M6, X7

### M7.1 Paliers et abonnements *(1,5 j)*
- [ ] **M7.1.1** Modèle de palier et d'abonnement : quota, canaux, utilisateurs, tools, modèles, bornes de rétention.
- [ ] **M7.1.2** Points d'application des limites dans le système.

### M7.2 Comptage et plafonds *(1,5 j)*
- [ ] **M7.2.1** Règle de comptage (fenêtre de 24 h par contact), compteurs Redis atomiques, consolidation dans `UsageRecord`.
- [ ] **M7.2.2** Plafonds de tokens par conversation et par mois.

### M7.3 Alertes et mode dégradé *(2 j)*
- [ ] **M7.3.1** Alertes à 80 % et 100 %, une seule fois par seuil et par période.
- [ ] **M7.3.2** Marge de tolérance paramétrable.
- [ ] **M7.3.3** Mode dégradé non silencieux : commandes ouvertes menées à terme, nouvelles conversations en `Waiting` avec message d'attente.

### M7.4 Recharges *(1 j)*
- [ ] **M7.4.1** `QuotaTopUp` : crédit manuel tracé, consommation après le quota du palier.

### M7.5 Administration plateforme *(2 j)*
- [ ] **M7.5.1** Rôle d'administrateur de la plateforme, création et suspension des tenants, attribution des paliers.
- [ ] **M7.5.2** Vue d'usage, de coût LLM et de marge par tenant.
- [ ] **M7.5.3** Outil de rejeu des messages en dead-letter.

### M7.6 Valeurs des paliers *(0,5 j)*
- [ ] **M7.6.1** Fixer les quotas et prix de Starter et Pro à partir du coût mesuré (M3) et des tarifs réels (X7).

### Critères de sortie M7
- [ ] **CS-M7.1** Un tenant à 80 % puis 100 % reçoit chaque alerte une seule fois.
- [ ] **CS-M7.2** Au-delà de la tolérance, une conversation avec commande ouverte se termine ; une nouvelle conversation passe en `Waiting`, jamais en silence.
- [ ] **CS-M7.3** Un crédit manuel est tracé et consommé après le quota du palier.
- [ ] **CS-M7.4** La marge par tenant est calculable depuis l'écran d'administration.

**Décisions à trancher** : marge de tolérance par défaut ; valeurs chiffrées des paliers (Q1) ; période de facturation.
**Démo de fin de jalon** : un tenant qui franchit 80 % puis 100 %, puis reçoit un crédit.
**Couvre** : FR-801 (quota), FR-902 à FR-905, FR-907, FR-908, FR-1101 à FR-1104.

---

## M8. Durcissement et mise en production

**Objectif** : rendre le produit digne de vrais clients.
**Estimation** : 14 j · **Début** : — · **Fin** : — · **Dépend de** : M7, X1

### M8.1 Rétention et données personnelles *(2,5 j)*
- [ ] **M8.1.1** Jobs de purge quotidiens : messages et commandes à 12 mois, médias à 90 jours, webhooks bruts ; journal de purge par tenant.
- [ ] **M8.1.2** Factures traitées selon la durée légale du pays (X6).
- [ ] **M8.1.3** Droit d'accès, d'export et d'effacement d'un contact.

### M8.2 Consentement marketing *(0,5 j)*
- [ ] **M8.2.1** Blocage de tout message proactif sans consentement enregistré.

### M8.3 Sécurité *(2,5 j)*
- [ ] **M8.3.1** MFA pour `Owner` et `Manager`.
- [ ] **M8.3.2** Revue des secrets, en-têtes de sécurité, CORS, CSRF.
- [ ] **M8.3.3** Tests d'injection de prompt, revue de l'isolation inter-tenants, analyse des dépendances.
- [ ] **M8.3.4** Revue selon une liste de contrôle de sécurité web (type OWASP).

### M8.4 Charge et chaos *(2 j)*
- [ ] **M8.4.1** Scénario de référence : 1 000 conversations par jour avec pics ; réglage des limites de concurrence par tenant.
- [ ] **M8.4.2** Tests de chaos : crash d'un worker, redémarrage de RabbitMQ, webhooks rejoués.

### M8.5 Exploitation *(2 j)*
- [ ] **M8.5.1** Sauvegardes chiffrées de PostgreSQL (copiées hors du VPS, par exemple dans un bucket R2 dédié) et sauvegarde du stockage d'objets ; restauration complète testée et chronométrée.
- [ ] **M8.5.2** Alertes (files, erreurs LLM, déconnexions de canaux, paiements en retard) et tableaux de bord.
- [ ] **M8.5.3** Procédure de déploiement et de retour arrière ; documentation d'exploitation.

### M8.6 Assistant de mise en route *(1,5 j)*
- [ ] **M8.6.1** Parcours guidé du gérant (profil, agent, catalogue, canal, paiement, test dans le bac à sable, activation).

### M8.7 WhatsApp Cloud API *(2 j)*
- [ ] **M8.7.1** Adaptateur complet : webhooks signés, envoi, médias, accusés.
- [ ] **M8.7.2** Templates, fenêtre de 24 h, refus des envois hors fenêtre avec erreur métier gérée par l'agent.
- [ ] **M8.7.3** Mêmes tests de contrat que Wuzapi ; mise en route d'un numéro réel (dépend de X1).

### M8.8 Recette MVP et conformité *(1 j)*
- [ ] **M8.8.1** Passer la liste des 10 critères du MVP (voir `03-plan.md`, section 6).
- [ ] **M8.8.2** Revue de conformité (protection des données, conditions WhatsApp et Meta) et décision de mise en production.

### Critères de sortie M8
- [ ] **CS-M8.1** Parcours complet sur WhatsApp Cloud API en staging.
- [ ] **CS-M8.2** Jeu d'évaluation au seuil, 0 prix inventé, 0 fuite de données.
- [ ] **CS-M8.3** Latence p90 inférieure à 10 s sous la charge de référence.
- [ ] **CS-M8.4** Tests d'isolation inter-tenants verts, y compris hors filtres applicatifs.
- [ ] **CS-M8.5** Aucun message perdu ni doublon de paiement aux tests de chaos.
- [ ] **CS-M8.6** Restauration complète depuis les sauvegardes hors-site réussie et chronométrée.
- [ ] **CS-M8.7** Rétention et droit à l'effacement opérationnels et testés.
- [ ] **CS-M8.8** Un gérant configure et active son agent seul en moins d'une heure.
- [ ] **CS-M8.9** Coût par conversation connu, paliers fixés, marge positive pour chaque palier.
- [ ] **CS-M8.10** Alertes d'exploitation actives, documentation d'exploitation écrite.

**Décisions à trancher** : fournisseur de sauvegarde hors-site ; politique de templates WhatsApp ; durée de rétention des traces d'agent.
**Démo de fin de jalon** : un nouveau tenant configuré de bout en bout par l'assistant, sur la Cloud API.
**Couvre** : FR-103 (MFA), FR-202, FR-206, FR-1002 à FR-1007, exigences non fonctionnelles.

---

## Remarque sur les estimations

La somme des estimations détaillées est affichée dans le tableau de bord. Elle se situe dans la fourchette haute de `03-plan.md` (15 à 19 semaines). C'est volontaire : mieux vaut un détail prudent qu'un calendrier optimiste. Recalibrer après M1 avec la vitesse réelle.
