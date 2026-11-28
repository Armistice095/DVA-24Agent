# 24Agent : Plan de construction

*24Agent by DVA Labs* · Version 0.1 · 26 novembre 2026 · Statut : brouillon à valider

Documents liés : `00-vision.md`, `01-architecture.md` (v0.4), `02-prd.md` (v0.3). Ce plan décrit **dans quel ordre** construire le MVP, avec des critères de sortie vérifiables pour chaque jalon.

---

## 1. Principes de planification

1. **Tranches verticales, pas couches horizontales.** Chaque jalon livre quelque chose qui fonctionne de bout en bout (un message entre, quelque chose en sort), même petit. On évite « toute la base d'abord, l'agent ensuite ».
2. **Le pipeline avant l'intelligence.** On construit d'abord la tuyauterie fiable avec un agent « écho », puis on y branche le LLM. Les bugs de concurrence, de doublons et de file se corrigent plus facilement sans le bruit d'un modèle.
3. **Le risque d'abord.** Les parties qui peuvent faire échouer le produit (fiabilité du pipeline, qualité de l'agent en français, coût par conversation, paiement) viennent tôt, avec un point de décision explicite.
4. **L'évaluation de l'agent grandit avec le produit.** Chaque jalon ajoute des scénarios au jeu d'évaluation ; rien ne se déploie sans le passer.
5. **Tout jalon se démontre** sur le tenant de démo, par un scénario WhatsApp réel (Wuzapi), pas seulement par des tests.
6. **Générique par construction.** Aucune exception propre à un client ; tout passe par la configuration du tenant.
7. **Les démarches externes démarrent maintenant**, en parallèle du code (section 3), car leurs délais ne dépendent pas de nous.

---

## 2. Hypothèses d'estimation

- Une personne développe à temps plein (toi), assistée par Claude pour la conception, le code et les revues. Si l'équipe est plus large, les jalons M2 et M3 peuvent se paralléliser.
- Les durées sont des **ordres de grandeur en semaines de développement à temps plein**, hors délais externes. Elles ne sont pas des engagements : à recalibrer après M1, quand la vitesse réelle sera connue.
- **Total indicatif : 15 à 19 semaines** pour atteindre le MVP prêt pour de vrais clients.
- Pas de dates calendaires tant que la disponibilité réelle n'est pas fixée.

---

## 3. Piste parallèle : démarches externes (à lancer dès maintenant)

| # | Démarche | Pourquoi | Besoin pour | Délai incertain |
|---|---|---|---|---|
| X1 | **Vérification Meta Business** et accès à la WhatsApp Cloud API | Seul chemin officiel pour des clients payants | M8 (production) | Oui, souvent long |
| X2 | **Compte FedaPay** (test puis production), clés API, secret de webhook | Paiement du MVP | M6 | Oui (validation du compte) |
| X3 | **Clé d'API Anthropic**, budget et limites de débit | Agent | M3 | Non |
| X4 | **VPS Linux** : commande, durcissement, domaine, DNS, certificat | Hébergement | M1 (staging), M8 | Faible |
| X5 | **Numéro WhatsApp de test** dédié et instance Wuzapi | Développement | M1 | Non |
| X6 | **Cadre légal facturation** du pays de lancement (numérotation, mentions, TVA, durée de conservation des factures) | Documents comptables | M5 | À cadrer avant M5 |
| X7 | Évaluation des tarifs réels (LLM, VPS, FedaPay, WhatsApp) pour fixer les paliers | Pricing | M7 | Non |

Si X1 traîne, le développement n'est pas bloqué (Wuzapi), mais **aucun client payant** ne peut être servi tant que la Cloud API n'est pas obtenue.

---

## 4. Vue d'ensemble des jalons

```mermaid
flowchart LR
    M0[M0 Fondations] --> M1[M1 Pipeline écho]
    M1 --> M2[M2 Catalogue et console]
    M1 --> M3[M3 Agent qui répond]
    M2 --> M3
    M3 --> M4[M4 Escalade et attente]
    M3 --> M5[M5 Commandes]
    M5 --> M6[M6 Paiements FedaPay]
    M4 --> M7[M7 Quotas et admin]
    M6 --> M7
    M7 --> M8[M8 Durcissement et production]
```

| Jalon | Livrable en une phrase | Durée indicative |
|---|---|---|
| **M0** Fondations | Solution, CI, infra locale, multi-tenant et sécurité de base prouvés | 1 à 1,5 sem. |
| **M1** Pipeline écho | Un message WhatsApp traverse tout le système et reçoit une réponse « écho », sans perte ni doublon | 1,5 à 2 sem. |
| **M2** Catalogue et console | Le tenant de démo existe, on voit les conversations en direct dans la console Blazor | 1,5 à 2 sem. |
| **M3** Agent qui répond | Claude répond depuis le catalogue, avec routage Haiku/Sonnet, coût suivi, bac à sable | 2 à 3 sem. |
| **M4** Escalade et attente | Passage à l'humain, mode `Waiting` actif, prise en main, notifications | 1,5 à 2 sem. |
| **M5** Commandes | Commande, confirmation explicite, devis et facture PDF | 2 sem. |
| **M6** Paiements FedaPay | Lien de paiement, callbacks, réconciliation, parcours complet payé | 2 sem. |
| **M7** Quotas et admin | Paliers, alertes, mode dégradé, recharges, administration DVA Labs | 1,5 sem. |
| **M8** Durcissement et production | Rétention, sécurité, charge, sauvegardes, déploiement VPS, Cloud API | 2 à 3 sem. |

M2 et M3 démarrent après M1 ; M3 dépend seulement du catalogue minimal de M2 (les tools de lecture), la console complète de M2 peut finir pendant M3.

---

## 5. Détail des jalons

Format : objectif, contenu, critères de sortie (tous obligatoires pour clore le jalon), exigences couvertes.

### M0. Fondations (1 à 1,5 sem.)

**Objectif** : un socle sain sur lequel tout le reste s'appuie, avec les garanties d'isolation prouvées *avant* d'y mettre des données.

**Contenu**
- Solution .NET 10 : `BuildingBlocks` (SharedKernel, Abstractions, Infrastructure.Core), hôtes `Api`, `Worker`, `Scheduler`, squelette des modules (Domain, Application, Infrastructure, Contracts).
- Dispatcher CQRS maison avec behaviors (validation, journalisation, transaction, tenant, mesure).
- Result pattern, conventions de code, `Directory.Build.props`, analyseurs, `.editorconfig`.
- `docker-compose` : PostgreSQL, Redis, RabbitMQ, Seq (le stockage d'objets est externe : Cloudflare R2).
- CI : build, tests, analyse de vulnérabilités des dépendances.
- Tests d'architecture (`NetArchTest`) : règles de dépendance des modules.
- Multi-tenant : `ITenantContext`, filtres globaux EF Core, intercepteur de `TenantId`, **RLS PostgreSQL**, rôle applicatif non propriétaire, **suite de tests d'isolation**.
- Outbox et inbox transactionnelles avec relais vers RabbitMQ (`RabbitMQ.Client`, ADR-022), idempotence consommateur.
- Observabilité de base : OpenTelemetry, Serilog, health checks.
- Module Tenancy minimal : tenant, utilisateurs, ASP.NET Core Identity + JWT, rôles.

**Critères de sortie**
- La CI est verte ; les tests d'architecture échouent si un module référence l'interne d'un autre.
- Un test prouve qu'une requête du tenant A ne lit jamais les données du tenant B, **y compris en contournant le filtre EF** (la RLS tient).
- Un événement écrit dans l'outbox n'est jamais perdu et ne produit qu'un seul effet, même après crash simulé du relais.
- Un utilisateur se connecte et obtient un JWT portant son `tenant_id`.

**Couvre** : FR-101, FR-102, FR-103 (hors MFA), FR-1001, FR-1006 (socle).

---

### M1. Pipeline écho (1,5 à 2 sem.)

**Objectif** : prouver la fiabilité de la tuyauterie avant d'y brancher l'IA.

**Contenu**
- Module Channels : `ChannelConnection`, `IChannelProvider`, adaptateur **Wuzapi** (réception, envoi texte/images/documents, présence, accusé de lecture), `InboundWebhookLog`.
- Webhook : vérification, journalisation du brut, publication, réponse < 1 s.
- Normalisation en `InboundMessage`, déduplication par identifiant externe.
- Module Conversations : `Contact`, `Conversation`, `Message`, états de livraison.
- Sérialisation par conversation (verrou Redis ou partition), **regroupement des messages rapprochés** (debounce).
- Envoi sortant via file, avec retry et dead-letter.
- **Simulation de frappe** : lu, « en train d'écrire », délai humanisé, découpage en bulles.
- Agent « écho » : répond en renvoyant le message reçu.
- Squelette de l'adaptateur `WhatsAppCloudChannelProvider` et premiers tests de contrat communs.
- Déploiement de staging sur le VPS (docker-compose).

**Critères de sortie**
- Un message WhatsApp envoyé au numéro de test revient en écho en moins de 3 s.
- Le même webhook rejoué 10 fois produit **une seule** réponse.
- Trois messages envoyés en quelques secondes produisent **une seule** réponse.
- Deux workers en parallèle ne traitent jamais la même conversation simultanément (test de charge simple).
- Un message dont l'envoi échoue est retenté puis arrive en dead-letter avec alerte.
- Le client voit « lu » puis « en train d'écrire » pendant le traitement.

**Couvre** : FR-201, FR-203, FR-204 (réception et stockage), FR-205, FR-404, FR-405, partiellement FR-202 et FR-206.

---

### M2. Catalogue, base de connaissance et console (1,5 à 2 sem.)

**Objectif** : donner à l'agent des données réelles et au gérant une fenêtre sur l'activité.

**Contenu**
- Module Catalog : produits, variantes, prix, stock, images (Cloudflare R2), import/export CSV avec rapport d'erreurs, base de connaissance (FAQ, politiques), frais de livraison.
- Console **Blazor Server** : coque (navigation, authentification, rôles), liste et détail des conversations, lecture en direct via SignalR, pages catalogue, connaissance, contacts, canaux, utilisateurs.
- Interface responsive en français.
- **Script de remplissage du tenant de démo** reproductible : entreprise fictive, ~30 produits, FAQ, politiques.
- Gestion des contacts et du consentement marketing.

**Critères de sortie**
- Le script crée le tenant de démo en une commande, et le recrée à l'identique.
- Un message WhatsApp apparaît dans la console **sans rafraîchir la page**.
- L'import CSV d'un catalogue de 500 lignes signale ses erreurs ligne par ligne et est idempotent.
- Les écrans principaux sont utilisables sur un écran de téléphone.

**Couvre** : FR-301, FR-302, FR-303, FR-305, FR-801 (version initiale), FR-802, FR-805, FR-806, FR-807, FR-1007 (enregistrement du consentement).

---

### M3. Agent qui répond (2 à 3 sem.) ★ point de décision n° 1

**Objectif** : l'agent répond correctement, en français, avec des données exactes, à un coût connu.

**Contenu**
- Module Agent : `ILlmClient` (implémentation Anthropic), `AgentRun` et étapes, boucle d'exécution avec plafonds (itérations, temps, tokens).
- **Tools de lecture** : `search_catalog`, `get_knowledge`, `get_customer_profile`, `check_order_status` (stub) ; validation de schéma, `ToolContext` fourni par le serveur.
- Prompts versionnés : global, modèle d'activité optionnel, consignes du tenant, contexte ; contenu client isolé et marqué non fiable.
- **Routage Haiku / Sonnet** (`IModelRouter`) avec règles déterministes et montée de modèle ; identifiants de modèles en configuration.
- Mémoire : résumé glissant, fiche contact ; réponse aux notes vocales (« écrivez-moi ») ; honnêteté sur la nature d'assistant automatisé.
- Garde-fous : validation de sortie, limitation de débit, résistance à l'injection.
- `UsageRecord` : tokens et coût par appel, par tenant.
- **Bac à sable** dans la console.
- Configuration de l'agent par le tenant (ton, consignes, règles), activation/pause.
- **Jeu d'évaluation v1** : scénarios de lecture (prix, stock, FAQ, hors périmètre, anglais, français familier, injection, demande de remise), exécutable en une commande, avec rapport.

**Critères de sortie**
- Le jeu d'évaluation v1 atteint le seuil défini (≥ 90 % de réponses correctes et dans le ton, 0 prix ou stock inventé, 0 fuite de consignes).
- Latence p90 < 10 s sur le tenant de démo, simulation de frappe incluse.
- Le **coût moyen par conversation** est mesuré et consigné (entrée du dimensionnement des paliers).
- Chaque réponse est explicable depuis son `AgentRun`.

**Point de décision n° 1 (go / ajuster)** : si la qualité en français local ou le coût par conversation sont hors cible, on ajuste *maintenant* (prompts, routage, découpage, modèle, périmètre) avant d'investir dans commandes et paiements.

**Couvre** : FR-104, FR-105, FR-106, FR-107, FR-204 (réponse), FR-401, FR-402, FR-403, FR-406 à FR-410, FR-901.

---

### M4. Escalade et mode d'attente (1,5 à 2 sem.)

**Objectif** : aucun client laissé sans réponse, un humain peut reprendre à tout moment.

**Contenu**
- Modes `Agent`, `Waiting`, `Human`, `Closed` et transitions (concurrence optimiste).
- Tool `escalate_to_human` et déclencheurs automatiques (demande explicite, colère, hors périmètre, échec de tool, faible confiance, litige).
- **Mode `Waiting` restreint** : message d'annonce unique, outils limités, recueil d'informations, politique d'assouplissement par motif.
- **Dossier de transfert** généré et mis à jour à chaque message.
- « Prendre la main » / « Rendre à l'agent » ; l'envoi d'un message depuis la console prend la main.
- Annulation de la réponse en cours si un humain prend la main (brouillon conservé).
- Notifications : console (badge, son), e-mail, push navigateur ; **re-notification** configurable ; réponse humaine uniquement via la console.
- File d'attente `Waiting` triée par ancienneté, délai de prise en charge mesuré et alerté.
- Horaires du tenant et message hors horaires.
- Scénarios d'évaluation v2 : escalade, client qui réécrit pendant l'attente, prise de main concurrente.

**Critères de sortie**
- Un client qui écrit 3 minutes après l'escalade reçoit une réponse utile, sans action sensible exécutée, sans phrase d'attente répétée.
- Après « Prendre la main », plus aucun message automatique ne part, **même si l'agent était en train de rédiger**.
- La re-notification part à l'échéance et cesse dès la prise en main.
- Le délai de prise en charge est visible dans le tableau de bord.

**Couvre** : FR-501 à FR-510, FR-803, FR-804, FR-509.

---

### M5. Commandes, devis et factures (2 sem.)

**Objectif** : l'agent mène une vente jusqu'à la commande confirmée.

**Contenu**
- Module Orders : `Order`, lignes, statuts et transitions contrôlées, `Quote`, `Invoice`.
- Tools `create_or_update_order`, `generate_quote`, `confirm_order` ; prix et totaux **toujours recalculés côté serveur**, frais de livraison par le code.
- Récapitulatif et **confirmation explicite** obligatoire avant `Confirmed`.
- Génération de PDF (devis, facture), numérotation séquentielle par tenant sans trou, informations légales configurables (cadrage X6).
- Gestion du stock : décrément à la commande payée, alerte de rupture.
- Console : liste et détail des commandes, modification, annulation, marquage « livrée », journal d'audit.
- Notification du responsable à la commande.
- Bascule sur Sonnet pendant le parcours de commande (stabilité du modèle).
- Scénarios d'évaluation v3 : commande complète, modification en cours, rupture de stock, demande de remise non autorisée, annulation.

**Critères de sortie**
- Une conversation WhatsApp conduit à une commande `Confirmed` sans intervention, avec un total exact au centime.
- Aucune commande confirmée sans accord explicite du client sur le jeu d'évaluation.
- Le PDF est généré avec numérotation correcte ; deux commandes simultanées ne produisent ni doublon ni trou de numéro.
- Aucune transition d'état illégale n'est possible, depuis l'agent comme depuis la console.

**Couvre** : FR-304, FR-601 à FR-606.

---

### M6. Paiements FedaPay (2 sem.) ★ point de décision n° 2

**Objectif** : le parcours complet « conversation → commande → paiement encaissé ».

**Contenu**
- Module Payments : `IPaymentProvider`, adaptateur `FedaPayPaymentProvider`, `PaymentRequest`, `PaymentEvent`, `PaymentProviderAccount` (clés chiffrées par tenant).
- Création de la transaction et du lien de paiement, montant lu depuis la commande.
- Webhook FedaPay : vérification de la signature (algorithme à confirmer, voir X2), stockage du brut, traitement **idempotent**.
- Machine à états `Created → Pending → Succeeded | Failed | Expired | Refunded`.
- **Réconciliation périodique** des paiements `Pending` (rattrape les callbacks perdus ou non rejoués).
- Expiration du lien et réémission.
- Annonce « paiement reçu » **uniquement** après l'événement `PaymentSucceeded`.
- Commande `Paid`, notification du responsable, mise à jour du stock.
- Scénarios d'évaluation v4 : paiement réussi, échoué, expiré, client qui dit « j'ai payé » sans preuve, capture d'écran, double clic sur le lien.

**Critères de sortie**
- Parcours complet démontré sur WhatsApp (Wuzapi) avec le **sandbox FedaPay** : question → commande → lien → paiement → « paiement reçu » → commande `Paid`.
- Un même webhook reçu deux fois ne produit qu'un seul effet.
- Un webhook « perdu » est rattrapé par la réconciliation dans le délai défini.
- Un client qui affirme avoir payé ne change pas le statut.

**Point de décision n° 2 (go / ajuster)** : valider que le paiement fonctionne de façon fiable avant de construire la couche commerciale (quotas, paliers). Si FedaPay pose problème (signature, rejeux, opérateurs), c'est le moment d'envisager un second agrégateur derrière la même interface.

**Couvre** : FR-701 à FR-707.

---

### M7. Usage, paliers, quotas et administration (1,5 sem.)

**Objectif** : protéger la marge et permettre de piloter les tenants.

**Contenu**
- Paliers (Starter, Pro) configurables : quota de conversations, nombre de canaux et d'utilisateurs, tools et modèles autorisés, bornes de rétention.
- Comptage des conversations (fenêtre de 24 h par contact), compteurs Redis consolidés dans `UsageRecord`, plafonds de tokens par conversation et par mois.
- Alertes à 80 % et 100 % (console, e-mail) ; marge de tolérance ; **mode dégradé non silencieux** (commandes ouvertes menées à terme, nouvelles conversations en `Waiting`).
- Recharges (`QuotaTopUp`) créditées manuellement.
- Administration plateforme DVA Labs : création, suspension, palier, usage, coût LLM et marge par tenant, rejeu des messages en dead-letter.
- Valeurs des paliers fixées à partir du coût mesuré (X7, M3).

**Critères de sortie**
- Un tenant qui atteint 80 % puis 100 % reçoit chaque alerte **une seule fois**.
- Au-delà de la tolérance, une conversation avec commande ouverte se termine ; une nouvelle conversation passe en `Waiting` avec message d'attente, **jamais en silence**.
- Un crédit manuel est tracé et consommé après le quota du palier.
- La marge par tenant est calculable depuis l'écran d'administration.

**Couvre** : FR-902 à FR-905, FR-907, FR-908, FR-1101 à FR-1104, FR-801 (quota).

---

### M8. Durcissement et mise en production (2 à 3 sem.)

**Objectif** : rendre le produit digne de vrais clients.

**Contenu**
- **Rétention** : jobs de purge quotidiens (messages et commandes 12 mois, médias 90 jours, webhooks bruts), factures traitées selon la durée légale, **droit d'accès, d'export et d'effacement** d'un contact.
- Consentement marketing appliqué à tout message proactif.
- **Sécurité** : MFA pour `Owner` et `Manager`, revue des secrets, en-têtes et CORS, test d'injection, revue d'isolation inter-tenants, analyse des dépendances.
- **Charge** : pics de messages, files, verrous ; réglage des limites de concurrence par tenant.
- **Exploitation** : sauvegardes PostgreSQL chiffrées (et sauvegarde du stockage d'objets) **copiées hors du VPS**, **restauration testée**, alertes (files, erreurs LLM, déconnexions, paiements en retard), tableaux de bord, procédure de déploiement et de retour arrière, documentation d'exploitation.
- Alertes de déconnexion de canal, états de connexion.
- **Assistant de mise en route** (parcours P1) pour qu'un gérant configure seul son tenant.
- **Bascule WhatsApp Cloud API** : adaptateur complet, templates, fenêtre de 24 h, tests de contrat identiques à Wuzapi (dépend de X1).
- Revue finale de la conformité (protection des données, conditions WhatsApp et Meta).

**Critères de sortie** : voir section 6 (« MVP prêt »).

**Couvre** : FR-202, FR-206, FR-1002 à FR-1007, FR-103 (MFA), exigences non fonctionnelles.

---

## 6. Critères de sortie du MVP (« prêt pour de vrais clients »)

Tous obligatoires :

1. Le parcours complet (question → commande → paiement FedaPay → confirmation) fonctionne sur la **WhatsApp Cloud API** en environnement de staging.
2. Le jeu d'évaluation (v1 à v4 et suivants) passe au seuil défini, avec 0 prix inventé et 0 fuite de données.
3. Latence de réponse p90 < 10 s sous la charge de référence (1 000 conversations par jour sur un tenant, avec pics).
4. Les tests d'isolation inter-tenants passent, y compris en contournant les filtres applicatifs.
5. Aucun message perdu ni doublon de paiement sur les tests de chaos (crash d'un worker, redémarrage de RabbitMQ, webhook rejoué).
6. Une **restauration complète** depuis les sauvegardes hors-site a été réussie et chronométrée.
7. La rétention et le droit à l'effacement sont opérationnels et testés.
8. Un gérant configure son tenant et active son agent **seul**, avec l'assistant de mise en route, en moins d'une heure.
9. Le coût par conversation est connu, les paliers sont fixés et la marge est positive pour chacun.
10. Les alertes d'exploitation sont actives et la documentation d'exploitation est écrite.

---

## 7. Définition de « terminé » (pour chaque tâche)

- Code revu, formaté, sans avertissement de l'analyseur.
- Tests unitaires du domaine ; tests d'intégration (contre les services du docker-compose, ADR-021) pour tout ce qui touche base, file ou fournisseur.
- Test d'isolation tenant pour tout nouvel agrégat.
- Traces et logs structurés avec `TenantId` et `ConversationId`.
- Scénarios d'évaluation ajoutés pour tout nouveau comportement de l'agent.
- Configuration par tenant plutôt que valeur en dur.
- Documentation mise à jour (architecture, ADR si une décision est prise).
- Démontré sur le tenant de démo.

---

## 8. Correspondance exigences → jalons

| Jalon | Exigences |
|---|---|
| M0 | FR-101, FR-102, FR-103 (hors MFA), FR-1001, FR-1006 (socle) |
| M1 | FR-201, FR-203, FR-204 (réception), FR-205, FR-404, FR-405 |
| M2 | FR-301, FR-302, FR-303, FR-305, FR-801 (initial), FR-802, FR-805, FR-806, FR-807, FR-1007 (enregistrement) |
| M3 | FR-104, FR-105, FR-106, FR-107, FR-204 (réponse), FR-401 à FR-403, FR-406 à FR-410, FR-901 |
| M4 | FR-501 à FR-510, FR-803, FR-804 |
| M5 | FR-304, FR-601 à FR-606 |
| M6 | FR-701 à FR-707 |
| M7 | FR-801 (quota), FR-902 à FR-905, FR-907, FR-908, FR-1101 à FR-1104 |
| M8 | FR-103 (MFA), FR-202, FR-206, FR-1002 à FR-1005, FR-1007 (application) |
| V2 | FR-207, FR-607, FR-708, FR-906 |

---

## 9. Risques de planification

| Risque | Effet | Mitigation |
|---|---|---|
| Vérification Meta (X1) très longue | Pas de client payant malgré un produit prêt | Lancer maintenant ; développer sur Wuzapi ; ne rien promettre de commercial avant l'obtention |
| Compte FedaPay lent à valider (X2) | M6 retardé | Ouvrir le compte dès cette semaine ; commencer par le sandbox |
| Signature ou rejeux FedaPay différents de l'attendu | Callbacks ratés ou non fiables | Vérifier la documentation avant M6 ; la réconciliation couvre ce cas ; point de décision n° 2 |
| Qualité de l'agent en français local en dessous de la cible | Retard de M3, produit peu crédible | Jeu d'évaluation dès M3 ; ajustement des prompts et du routage ; point de décision n° 1 |
| Coût par conversation plus élevé que prévu | Marge négative | Mesure dès M3 ; plafonds de tokens ; routage ; prompt caching ; palier ajusté |
| Estimations optimistes (une personne, périmètre large) | Dérive de calendrier | Recalibrer après M1 ; couper le périmètre (FR « Should ») avant de reculer la qualité |
| Blazor Server : coupures de connexion, état par circuit | Console instable sur réseau faible | Reconnexion et reprise d'état soignées dès M2 ; test sur connexion lente ; sessions persistantes si plusieurs instances |
| VPS unique | Panne ou perte de données | Sauvegardes hors-site et restauration testée en M8 |
| Dérive vers du sur-mesure pour un futur client | Produit non générique | Règle « tout est configuration » ; revue de chaque demande |
| Wuzapi instable ou numéro de test bloqué | Perte de l'environnement de dev | Numéro dédié, faible volume ; l'adaptateur Cloud API prêt en parallèle |

---

## 10. Ordre de sacrifice si le temps manque

Si le calendrier glisse, on réduit le périmètre dans cet ordre, **sans toucher** à la sécurité, à l'isolation ni à la fiabilité du pipeline :

1. Modèles d'activité optionnels (FR-105).
2. Transparence détaillée des `AgentRun` dans la console (FR-804).
3. Zones de livraison avancées (FR-305), frais fixes à la place.
4. Vue de marge détaillée dans l'administration (FR-1102).
5. Retour automatique à l'agent après inactivité humaine (déjà optionnel).

---

## 11. Après le MVP (V2, ordre probable)

1. Prise de rendez-vous (calendriers, créneaux, rappels).
2. Compréhension des notes vocales (transcription) et langues locales parlées.
3. Marketing automatisé : images produits adaptées au client, vidéos.
4. Connexion directe MTN MoMo, puis Stripe et PayPal.
5. Messenger, e-mail, puis TikTok si l'accès le permet.
6. Achat de recharges en libre-service et facturation automatique des abonnements.
7. Applications mobile et desktop.

---

## 12. Prochaine action immédiate

**Cette semaine** : lancer les démarches X1 (Meta), X2 (FedaPay), X3 (clé Anthropic), X4 (VPS) et X5 (numéro de test et Wuzapi).

**Démarrage de M0** : créer la solution et son squelette, puis dans cet ordre :
1. Structure de la solution, `BuildingBlocks`, hôtes, `docker-compose`.
2. CI et tests d'architecture.
3. Dispatcher CQRS et behaviors.
4. Multi-tenant : contexte, filtres, RLS et tests d'isolation.
5. Outbox/inbox et relais RabbitMQ.
6. Tenancy minimal avec Identity et JWT.
