# 24Agent (DVA Labs) : consignes pour l'agent de code

SaaS B2B multi-tenant : un agent IA gère la relation client (WhatsApp, commandes, paiements). Monolithe modulaire .NET 10, Clean Architecture. Le fondateur (Armistice) est développeur .NET senior : sois direct et technique.

## Où est la vérité (à lire à la demande, pas en entier)
- `docs/04-plan-detaille.md` : tâches cochables et état d'avancement. **Source de vérité de ce qu'il faut faire.**
- `docs/JOURNAL.md` : décisions (D-xxx), points en suspens (S-xx), historique. Ne jamais supprimer d'entrée.
- `docs/01-architecture.md` : architecture et ADR. Principes §2, règles de dépendance §5.3.
- `docs/02-prd.md` : exigences (FR-xxx). `docs/03-plan.md` : jalons. `docs/00-vision.md` : contexte.
Avant une tâche, lis seulement les sections utiles (utilise grep sur l'identifiant, ex. `M0.5.2`).

## Stack
.NET 10 / C#, ASP.NET Core Minimal APIs, EF Core + Npgsql (PostgreSQL 16, RLS), RabbitMQ 4.4 via `RabbitMQ.Client` (outbox/inbox maison), Redis, Blazor Server (console), SignalR, Cloudflare R2 (API S3), xUnit + NetArchTest. Le LLM est Claude (Haiku/Sonnet), derrière une abstraction.

## Commandes (depuis la racine du dépôt)
- `dotnet build` : `TreatWarningsAsErrors` est actif, **0 avertissement exigé**.
- `dotnet test` : les tests d'intégration exigent PostgreSQL et RabbitMQ (docker compose). Sans eux, ils échouent : ne le « corrige » pas en désactivant les tests.
- Infra locale : `deploy/dev/docker-compose.yml` (PostgreSQL, Redis, RabbitMQ, Seq). Docker tourne dans WSL, ou dans GitHub Codespaces (`.devcontainer/`, services déjà démarrés, joints par nom d'hôte via variables d'environnement). Ne démarre, n'arrête ni ne supprime de conteneur ou de volume sans demander.
- `python tools/progress.py` : recalcule le tableau de bord du plan détaillé.
- Le chemin du projet contient un espace : toujours mettre les chemins entre guillemets.

## Règles d'architecture (vérifiées par `tests/Agent24.Architecture.Tests`)
- `Domain` ne dépend que de `SharedKernel`. `Application` dépend de `Domain` et des abstractions. `Infrastructure` dépend d'`Application` et `Domain`.
- Un module ne référence **jamais** le Domain, l'Application ni l'Infrastructure d'un autre module : seulement son `Contracts`.
- Un module ne lit jamais les tables d'un autre module. Chaque module a son `DbContext` et son schéma PostgreSQL.
- Les hôtes (`Api`, `Worker`, `Scheduler`) passent par `CompositionRoot`.
- L'`Application` ne dépend pas du broker (RabbitMQ).
- Pas de repository générique. CQRS avec dispatcher maison (pas de MediatR, pas de MassTransit). `Result` pour les erreurs métier, exceptions pour l'anormal.

## Principes non négociables
1. Le LLM propose, le code décide : prix, stocks, montants, statuts viennent toujours de la base.
2. Idempotence partout (webhooks rejoués). Publication au moins une fois, effet en base exactement une fois.
3. Isolation des tenants : filtre EF **et** RLS PostgreSQL. Toute entité d'un tenant hérite de `TenantAggregateRoot`/`TenantEntity`, avec RLS activée dans sa migration et un test d'isolation.
4. Aucun secret ni donnée propre à un client dans le code. Pas de lecture des fichiers `.env`.
5. Tout fournisseur externe (canal, LLM, paiement, stockage) est derrière une abstraction.

## Style
- Identifiants de code en anglais. Commentaires XML et messages d'erreur métier en français (comme le code existant). Respecter `.editorconfig` (4 espaces, LF, namespaces file-scoped).
- Les versions de paquets se déclarent dans `Directory.Packages.props` (gestion centralisée), jamais dans les `.csproj`.
- Ne pas ajouter de dépendance sans le dire. Ne pas contourner un test ou un avertissement : corriger la cause.

## Méthode de travail
- Une tâche du plan à la fois. Avant de coder : annonce en quelques lignes ton approche et les fichiers touchés.
- Une tâche n'est « terminée » que si `dotnet build` (0 avertissement) et `dotnet test` passent **et que tu les as réellement exécutés**. Dis-le clairement quand tu n'as pas pu vérifier quelque chose ; n'affirme jamais qu'un test passe sans l'avoir lancé.
- Après chaque tâche terminée : coche-la dans `docs/04-plan-detaille.md`, relance `tools/progress.py`, ajoute une entrée au `docs/JOURNAL.md` (voir le skill `execute-plan-task`).
- En cas de doute sur un choix d'architecture non tranché dans les docs, pose la question au lieu d'inventer. Ne modifie pas `docs/00-vision.md`.
- Ne fais pas de `git commit` ni de `git push` sans demande explicite.
