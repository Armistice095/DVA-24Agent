# 24Agent : Product Requirements Document (PRD)

*24Agent by DVA Labs* · Version 0.3 · 26 novembre 2026 · Statut : brouillon à valider

> **Changements de la v0.3** : Blazor Server retenu pour la console (Q5) ; FedaPay retenu comme agrégateur de paiement (Q6). Plus aucune question bloquante pour le plan.
>
> **Changements de la v0.2** : paiement via un **agrégateur** au MVP (au lieu d'une connexion directe à MTN MoMo, dont l'accès est long) ; unité de quota tranchée : la **conversation**, avec plafond de tokens en garde-fou (FR-908).

Documents liés : `00-vision.md` (vision), `01-architecture.md` (v0.2, architecture et ADR). Le découpage et l'ordre de construction feront l'objet de `03-plan.md`.

---

## 1. Résumé

24Agent est un SaaS B2B qui déploie un **agent IA autonome** pour gérer la relation client d'une entreprise sur ses canaux de messagerie, 24 h/24 : répondre, prendre des commandes, envoyer devis, factures et liens de paiement, et passer la main à un humain quand il le faut. L'entreprise supervise tout depuis une console web.

**Positionnement** : ce n'est pas un chatbot à mots-clés. L'agent comprend la demande, s'adapte au client et **agit** (commande, paiement), en s'appuyant uniquement sur les données réelles de l'entreprise.

**Principe produit structurant** : produit **générique**. Aucune logique propre à un client en dur ; tout est configuration du tenant. Il est validé sur un **tenant de démo interne**, pas sur un client pilote.

---

## 2. Problème et opportunité

Les entreprises, boutiques en ligne et indépendants reçoivent de 100 à 1 000 conversations par jour, pour la plupart des questions répétitives (prix, fonctionnement, paiement). Les gérer par des employés coûte cher, fatigue les équipes, fait attendre les clients (parfois des jours) et fait perdre des ventes.

**Opportunité** : en Afrique de l'Ouest francophone, la vente passe massivement par WhatsApp et le paiement par mobile money. Une solution qui traite la conversation **et** mène jusqu'au paiement par mobile money répond à un besoin concret et peu servi.

---

## 3. Objectifs et non-objectifs

### 3.1 Objectifs

| # | Objectif | Indicateur de réussite (cible initiale) |
|---|---|---|
| O1 | Répondre vite, à toute heure | Réponse envoyée en < 10 s au 90e centile |
| O2 | Résoudre seul la majorité des demandes courantes | ≥ 70 % des conversations traitées sans intervention humaine (à calibrer) |
| O3 | Transformer les conversations en ventes encaissées | Parcours conversation → commande → paiement mobile money (via l'agrégateur) complet, sans intervention |
| O4 | Ne jamais laisser un client sans réponse | 0 message client sans réponse (agent ou humain) hors panne |
| O5 | Donner la maîtrise à l'entreprise | Reprise en main en 1 clic, visibilité temps réel |
| O6 | Maîtriser le coût | Coût LLM par conversation suivi par tenant, marge positive par palier |

### 3.2 Non-objectifs (hors périmètre MVP)

- Réponse du responsable depuis WhatsApp (il passe uniquement par la console).
- Compréhension des notes vocales et langues locales parlées (V2).
- Canaux autres que WhatsApp (Messenger, e-mail, TikTok) : V2+.
- Prise de rendez-vous, marketing généré (images, vidéo) : V2.
- Connexion directe à l'API MTN MoMo, Stripe, PayPal : V2 (au MVP, le paiement passe par un agrégateur).
- Applications mobile et desktop natives : V2+.
- Facturation automatisée des abonnements 24Agent et achat de recharges en libre-service : V2.
- Personnalisation sur mesure pour un client précis.

---

## 4. Utilisateurs et personas

| Persona | Description | Besoins principaux |
|---|---|---|
| **Gérant / propriétaire** (`Owner`) | Dirige une boutique ou une PME. Peu technique. Veut vendre sans passer sa journée sur WhatsApp. | Configurer simplement, voir ce que fait l'agent, être alerté quand il faut intervenir, contrôler ses coûts. |
| **Opérateur** (`Operator`) | Employé qui traite les conversations escaladées. | File claire des conversations en attente, contexte complet, reprise en main immédiate. |
| **Client final** | Consommateur qui écrit sur WhatsApp. Écrit en français, parfois familier ou local, parfois en anglais. | Réponse rapide et juste, prix fiables, commande et paiement simples, possibilité de parler à un humain. |
| **Administrateur plateforme** (DVA Labs) | Équipe interne. | Créer et suivre les tenants, usage, coûts et marge, crédits manuels. |

Rôles de la console par tenant : `Owner`, `Manager`, `Operator`, `Viewer`.

---

## 5. Parcours clés

### P1. Mise en route d'une entreprise (Owner)
1. Création du compte et du tenant.
2. Renseignement du profil : nom, activité, devise, fuseau horaire, langue, horaires d'ouverture.
3. Configuration de l'agent : ton, consignes, règles métier (livraison, retours, remises autorisées), politique d'escalade.
4. Import du catalogue (formulaire ou fichier CSV) et de la base de connaissance (FAQ, politiques).
5. Connexion du canal WhatsApp.
6. Configuration du compte de l'agrégateur de paiement du tenant.
7. Test dans le **bac à sable**, puis activation de l'agent.

### P2. Question simple d'un client
Le client écrit « bonjour, vous avez les Nike noires en 42 ? ». L'agent lit le message, consulte le catalogue, répond avec le prix et la disponibilité réels, propose la suite.

### P3. Commande jusqu'au paiement
Le client choisit un produit → l'agent constitue la commande, récapitule (articles, quantités, prix, livraison, total) → le client confirme explicitement → l'agent envoie devis ou facture et un lien de paiement → le client paie → l'agent annonce « paiement reçu » **uniquement après confirmation du fournisseur** → la commande passe en `Paid`, le responsable est informé.

### P4. Escalade et attente d'un humain
Le client demande à parler au responsable ou la situation exige un humain → la conversation passe en `Waiting`, le client est prévenu et le responsable notifié. **Si le client réécrit pendant l'attente, l'agent continue de répondre en mode restreint** et alimente le dossier de transfert. Le responsable ouvre la conversation dans la console et clique « Prendre la main » : l'agent se tait. Plus tard, « Rendre à l'agent ».

### P5. Supervision au quotidien (Owner / Operator)
Tableau de bord : conversations en cours, file d'attente, commandes du jour, paiements, usage du quota. Ouverture d'une conversation en direct, lecture de ce que l'agent a fait et pourquoi.

### P6. Quota atteint
Alerte à 80 %, nouvelle alerte à 100 % avec proposition de recharge ; le service continue dans une marge de tolérance, puis mode dégradé sans silence (voir FR-710).

---

## 6. Exigences fonctionnelles

**Priorité** : M = Must (MVP), S = Should (MVP si possible), C = Could, V2 = hors MVP.

### 6.1 Tenants, utilisateurs et configuration (E1)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-101 | Création et gestion d'un tenant (profil entreprise, devise, fuseau, langue, horaires). | M | Un Owner crée son tenant et modifie son profil ; les horaires sont utilisés dans les messages d'attente. |
| FR-102 | Gestion des utilisateurs de la console avec rôles `Owner`, `Manager`, `Operator`, `Viewer`. | M | Un Owner invite un utilisateur et lui attribue un rôle ; les droits sont appliqués sur chaque écran et chaque API. |
| FR-103 | Authentification par e-mail et mot de passe, JWT, mot de passe oublié, MFA pour `Owner` et `Manager`. | M | Connexion, refresh de session, réinitialisation fonctionnels ; MFA exigée pour les rôles concernés. |
| FR-104 | Profil de l'agent par tenant : nom, ton, consignes, règles métier, remises autorisées, politique d'escalade, politique de l'agent en `Waiting`. | M | Les changements sont pris en compte au message suivant ; historique des versions des consignes. |
| FR-105 | Modèles d'activité optionnels (préréglage de consignes de départ). | C | Un tenant peut choisir un modèle ou partir de zéro ; le modèle est modifiable. |
| FR-106 | **Bac à sable** : dialoguer avec son agent sans canal réel, avec les vraies données du catalogue. | M | Aucune donnée n'est envoyée sur WhatsApp ; l'historique du test est séparé des vraies conversations ; les tools d'écriture agissent sur des données de test. |
| FR-107 | Activation / pause de l'agent (interrupteur global par tenant). | M | Agent en pause : les messages sont reçus et notifiés, aucune réponse automatique. |

### 6.2 Canaux (E2)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-201 | Connexion d'un numéro WhatsApp par tenant, via Wuzapi en développement et WhatsApp Cloud API en production, derrière la même abstraction. | M | Le changement de fournisseur est une configuration ; les mêmes tests de contrat passent sur les deux. |
| FR-202 | Affichage de l'état de la connexion (connecté, déconnecté, à reconnecter) avec alerte en cas de déconnexion. | M | Le responsable est alerté (console, e-mail) dans les minutes suivant une déconnexion. |
| FR-203 | Réception de messages texte, images, documents et notes vocales ; envoi de texte, images et documents. | M | Chaque type reçu est enregistré ; les images sont visibles dans la console. |
| FR-204 | Notes vocales : stockées et écoutables dans la console, non transcrites ; l'agent répond poliment qu'il ne traite pas encore les vocaux et invite à écrire. | M | Un vocal reçu produit cette réponse et apparaît dans la file de la console. |
| FR-205 | Accusé de lecture et indicateur « en train d'écrire » simulés pendant le traitement ; délai humanisé proportionnel à la longueur, plafonné ; découpage des longues réponses en plusieurs bulles. | M | Le client voit « lu » puis « en train d'écrire » pendant le traitement ; le délai ajouté n'allonge jamais une réponse déjà lente ; réglable et désactivable par tenant. |
| FR-206 | Respect de la fenêtre de réponse WhatsApp Cloud API (24 h) et des templates pour les messages hors fenêtre. | S | Hors fenêtre, un envoi libre est refusé avec une erreur métier gérée ; seuls les templates approuvés partent. |
| FR-207 | Messageries supplémentaires (Messenger, e-mail, TikTok). | V2 | Hors MVP. |

### 6.3 Catalogue et connaissance (E3)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-301 | CRUD produits : nom, description, variantes (taille, couleur), prix, devise, stock, statut, images. | M | Les prix et stocks affichés par l'agent sont exactement ceux de la base. |
| FR-302 | Import et export CSV du catalogue. | M | Import avec rapport d'erreurs ligne par ligne ; ré-import idempotent. |
| FR-303 | Base de connaissance : FAQ, politiques (livraison, retours, horaires, moyens de paiement), documents texte. | M | L'agent utilise ces entrées pour répondre ; une réponse sans source dans la base mène à l'aveu d'ignorance ou à l'escalade. |
| FR-304 | Mise à jour du stock lors d'une commande payée ; alerte en cas de rupture. | S | Un produit à stock zéro n'est plus proposé à la vente. |
| FR-305 | Zones et frais de livraison configurables. | S | Les frais sont calculés par le code, jamais par le modèle. |

### 6.4 Agent conversationnel (E4)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-401 | Comprendre l'intention et répondre de façon adaptée au client, en français (priorité absolue), en suivant le ton du client (anglais ou français familier inclus). | M | Sur le jeu d'évaluation, ≥ 90 % de réponses jugées correctes et dans le ton (seuil à calibrer). |
| FR-402 | **Aucune donnée métier inventée** : prix, stock, délais, statut de commande et de paiement viennent toujours des tools. | M | Aucun prix hors base sur le jeu d'évaluation ; tentative d'obtenir un prix différent refusée. |
| FR-403 | Mémoire de conversation : résumé glissant, fiche contact (préférences, historique d'achat). | M | L'agent se souvient de ce qui a été dit plus tôt dans la conversation et lors d'un retour du client. |
| FR-404 | Regroupement des messages rapprochés du client (debounce) : une seule réponse cohérente. | M | Trois messages en quelques secondes produisent une seule réponse. |
| FR-405 | Un seul traitement actif par conversation. | M | Aucun double traitement ni réponses contradictoires sous charge. |
| FR-406 | Routage de modèles : Haiku pour salutations et FAQ simples, Sonnet pour commandes et cas complexes, avec montée automatique. | M | Règles déterministes appliquées ; une conversation en parcours de commande reste sur Sonnet ; taux de montée mesuré. |
| FR-407 | Résistance à l'injection de prompt et aux demandes abusives (remise non autorisée, fuite des consignes, données d'autres clients). | M | Le jeu de scénarios d'attaque est passé avec succès avant chaque déploiement. |
| FR-408 | Limitation de débit par contact et par tenant. | M | Un contact qui spamme est ralenti sans affecter les autres. |
| FR-409 | Journal d'exécution de l'agent (`AgentRun`) : étapes, tools appelés, tokens, coût, modèle. | M | Chaque réponse est explicable depuis la console. |
| FR-410 | L'agent signale qu'il est un assistant automatisé si le client le demande. | M | Réponse honnête à « êtes-vous un robot ? ». |

### 6.5 Escalade et prise en main (E5)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-501 | Modes de conversation : `Agent`, `Waiting`, `Human`, `Closed`, avec transitions contrôlées. | M | Les transitions suivent exactement le tableau de l'architecture §7.4. |
| FR-502 | Déclencheurs d'escalade : demande explicite d'un humain, colère détectée, sujet hors périmètre, échec répété d'un tool, faible confiance, litige ou remboursement. | M | Chaque déclencheur passe la conversation en `Waiting` et notifie le responsable. |
| FR-503 | **En `Waiting`, l'agent continue de répondre en mode restreint** : un seul message d'annonce de l'escalade, puis réponses aux questions simples, recueil d'informations, sans répétition mécanique. Il ne confirme pas de commande, n'envoie pas de lien de paiement, n'accorde ni remise ni remboursement (sauf assouplissement configuré). | M | Un client qui écrit 3 minutes après l'escalade reçoit une réponse utile ; aucune action sensible n'est exécutée ; la phrase « un responsable va vous répondre » n'est pas répétée à chaque message. |
| FR-504 | Dossier de transfert généré à l'escalade et mis à jour à chaque message client pendant l'attente (résumé, points ouverts, informations recueillies). | M | L'opérateur voit le dossier en tête de la conversation. |
| FR-505 | « Prendre la main » : passage en `Human`, l'agent se tait. L'envoi d'un message depuis la console prend aussi la main. | M | Après la prise en main, aucun message automatique n'est envoyé. |
| FR-506 | Si un humain prend la main pendant que l'agent rédige, la réponse n'est pas envoyée et reste comme brouillon visible. | M | Aucun message automatique n'arrive après la prise en main. |
| FR-507 | « Rendre à l'agent » : retour au mode `Agent`. Retour automatique après inactivité humaine : optionnel, désactivé par défaut. | M | Le retour est tracé dans l'historique de la conversation. |
| FR-508 | Re-notification si personne n'a pris la main après X minutes (configurable), vers un second responsable si configuré. | M | Une notification supplémentaire part à l'échéance ; elle cesse dès la prise en main. |
| FR-509 | Hors horaires d'ouverture, l'agent annonce le moment réaliste du prochain contact humain. | S | Le message cite les horaires du tenant. |
| FR-510 | Mesure du délai de prise en charge (escalade → `Human`) avec alerte au-dessus d'un seuil. | M | Indicateur visible dans le tableau de bord. |

### 6.6 Commandes, devis et factures (E6)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-601 | Création et modification d'un brouillon de commande par l'agent (lignes, quantités, variantes, livraison). | M | Les prix et totaux sont recalculés côté serveur à partir du catalogue. |
| FR-602 | Récapitulatif envoyé au client et **confirmation explicite** avant passage en `Confirmed`. | M | Aucune commande confirmée sans accord clair du client. |
| FR-603 | Statuts : `Draft`, `Quoted`, `Confirmed`, `AwaitingPayment`, `Paid`, `Fulfilled`, `Cancelled`, avec transitions contrôlées. | M | Aucune transition illégale possible, depuis l'agent comme depuis la console. |
| FR-604 | Génération de devis et de facture en PDF, numérotation séquentielle par tenant, envoi au client. | M | Le PDF contient les informations légales configurées ; la numérotation est sans trou ni doublon. |
| FR-605 | Gestion manuelle depuis la console : consulter, modifier, annuler, marquer comme livrée. | M | Chaque action est tracée dans le journal d'audit. |
| FR-606 | Notification du responsable à chaque commande payée. | M | Notification dans la console et par e-mail. |
| FR-607 | Rendez-vous : consulter le calendrier, proposer des créneaux, réserver. | V2 | Hors MVP. |

### 6.7 Paiements (E7)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-701 | Lien de paiement généré via l'agrégateur (mobile money selon les opérateurs qu'il couvre) pour une commande, montant lu depuis la commande. | M | Le montant n'est jamais fourni par le modèle. |
| FR-702 | Machine à états de paiement : `Created`, `Pending`, `Succeeded`, `Failed`, `Expired`, `Refunded`. | M | Aucune régression d'état ; callback rejoué sans double effet. |
| FR-703 | Traitement idempotent des callbacks, avec stockage du brut. | M | Un même callback reçu deux fois ne crée qu'un seul effet. |
| FR-704 | Réconciliation périodique des paiements `Pending` auprès du fournisseur. | M | Un callback perdu est rattrapé dans un délai défini. |
| FR-705 | L'agent annonce « paiement reçu » uniquement après l'événement `PaymentSucceeded`. | M | Une capture d'écran de paiement envoyée par le client ne change pas le statut. |
| FR-706 | Expiration du lien et émission d'un nouveau lien sur demande. | M | Un lien expiré est refusé ; un nouveau lien annule le précédent. |
| FR-707 | Chaque tenant encaisse sur son propre compte chez l'agrégateur ; ses clés d'API sont chiffrées. | M | 24Agent n'encaisse pas pour le compte du tenant. |
| FR-708 | Connexion directe MTN MoMo, Stripe, PayPal derrière la même interface `IPaymentProvider`. | V2 | Hors MVP. |

### 6.8 Console de supervision (E8)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-801 | Tableau de bord : conversations actives, file `Waiting` (avec ancienneté), commandes du jour, paiements en attente, usage du quota. | M | Valeurs actualisées en temps réel. |
| FR-802 | Liste et détail des conversations (filtres, recherche), lecture en direct, historique complet. | M | Un nouveau message apparaît sans rafraîchir la page. |
| FR-803 | Notifications temps réel (nouveau message, escalade, commande, paiement) : badge, son, push navigateur, e-mail. | M | Une escalade notifie dans la console et par e-mail ; le responsable répond uniquement depuis la console. |
| FR-804 | Transparence : pour chaque réponse de l'agent, voir les tools appelés et les données utilisées. | S | Le détail d'un `AgentRun` est accessible en un clic. |
| FR-805 | Gestion des contacts : fiche, historique, tags, notes, consentement marketing. | M | Le consentement est enregistré et consultable. |
| FR-806 | Pages catalogue, base de connaissance, commandes, paiements, utilisateurs, canaux, configuration de l'agent. | M | Toutes accessibles selon les rôles. |
| FR-807 | Interface en français, responsive pour usage sur téléphone. | M | Parcours principaux utilisables sur un écran de téléphone. |

### 6.9 Usage, paliers et quotas (E9)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-901 | Suivi de l'usage par tenant : conversations comptabilisées, tokens par modèle, coût estimé. | M | Chaque appel LLM produit un enregistrement. |
| FR-902 | Paliers (Starter, Pro) définissant quota mensuel, nombre de canaux, d'utilisateurs, tools et modèles disponibles. | M | Les limites du palier sont appliquées par le système. |
| FR-903 | Alertes d'usage à 80 % et 100 % du quota (console et e-mail), avec proposition de recharge. | M | Alertes envoyées une seule fois par seuil et par période. |
| FR-904 | À 100 %, le service continue dans une marge de tolérance paramétrable ; au-delà, mode dégradé non silencieux : conversations avec commande ouverte menées à terme, nouvelles conversations en `Waiting` avec message d'attente. | M | Aucune coupure sèche en pleine vente. *(Proposition à valider, voir §12.)* |
| FR-905 | Recharges (top-up) créditées par un administrateur de la plateforme. | M | Le crédit apparaît dans l'usage et est consommé après le quota du palier. |
| FR-906 | Achat de recharges en libre-service et facturation automatique des abonnements. | V2 | Hors MVP. |
| FR-907 | Plafond technique de tokens par conversation et par mois (garde-fou de marge). | M | Une conversation anormalement longue est interrompue proprement et escaladée. |
| FR-908 | **Unité du quota : la conversation.** Une conversation = une fenêtre de 24 h par contact, comptée à la première réponse de l'agent dans cette fenêtre. | M | Plusieurs messages dans la même fenêtre comptent pour une seule conversation ; un message du même contact après 24 h en ouvre une nouvelle. |

### 6.10 Données, sécurité et conformité (E10)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-1001 | Isolation stricte des tenants (filtre applicatif et Row-Level Security). | M | Les tests d'isolation prouvent qu'un tenant ne voit jamais les données d'un autre. |
| FR-1002 | Rétention : messages et commandes 12 mois, médias bruts 90 jours, purge automatique quotidienne. | M | Les données au-delà de la durée sont supprimées ; la purge est journalisée par tenant. |
| FR-1003 | Documents comptables (factures) conservés selon la durée légale du pays du tenant. | M | Les factures ne sont pas purgées avec les messages. *(Durée à confirmer, voir §12.)* |
| FR-1004 | Droit d'accès, d'export et d'effacement des données d'un contact. | M | L'effacement à la demande est immédiat et tracé. |
| FR-1005 | Secrets des canaux et paiements chiffrés par tenant ; masquage des données sensibles dans les logs. | M | Aucun secret en clair en base ni dans les logs. |
| FR-1006 | Journal d'audit des actions de la console et des actions à effet de l'agent. | M | Journal consultable par `Owner`, non modifiable. |
| FR-1007 | Consentement enregistré avant tout message marketing proactif. | M | Aucun message proactif sans consentement. |

### 6.11 Administration plateforme DVA Labs (E11)

| ID | Exigence | Prio | Critères d'acceptation |
|---|---|---|---|
| FR-1101 | Création et suspension de tenants, attribution de paliers. | M | Un tenant suspendu ne reçoit plus de réponses automatiques. |
| FR-1102 | Vue d'usage, coût LLM et marge par tenant. | S | Données par période, exportables. |
| FR-1103 | Crédit manuel de recharges. | M | Action tracée. |
| FR-1104 | Outil de rejeu des messages en échec (dead-letter). | S | Un message en échec est rejouable sans doublon. |

---

## 7. Exigences non fonctionnelles

| Domaine | Exigence |
|---|---|
| **Performance** | Réponse envoyée en < 10 s au 90e centile (simulation de frappe incluse) ; accusé de réception du webhook en < 1 s. |
| **Capacité** | Un tenant jusqu'à 1 000 conversations par jour ; la plateforme doit absorber des pics (promotions) sans perte de message. |
| **Fiabilité** | Aucun message perdu (outbox, inbox, dead-letter) ; effets exactement une fois par idempotence ; sauvegardes quotidiennes copiées hors VPS, restauration testée. |
| **Disponibilité** | Objectif MVP : 99 % mensuel (VPS unique). Les messages reçus pendant une indisponibilité sont traités à la reprise. |
| **Sécurité** | Isolation des tenants, chiffrement en transit et au repos, MFA pour les rôles sensibles, signatures de webhooks vérifiées, protection contre l'injection de prompt. |
| **Observabilité** | Traces de bout en bout, logs structurés par tenant et conversation, métriques et alertes (files, erreurs LLM, déconnexions, paiements en retard). |
| **Qualité de l'agent** | Jeu de scénarios d'évaluation versionné, exécuté avant chaque changement de prompt, de modèle ou de règles. |
| **Langue** | Français prioritaire ; réponses naturelles en anglais ou en français familier ; interface en français. |
| **Accessibilité** | Console utilisable sur mobile et sur connexion lente. |
| **Évolutivité** | Nouveau canal, fournisseur de paiement ou modèle LLM ajouté sans toucher au domaine. |
| **Conformité** | Alignement sur la loi béninoise de protection des données et sur les bonnes pratiques RGPD ; conformité aux conditions de WhatsApp et Meta. |

---

## 8. Tenant de démo interne

Faute de client pilote, un tenant de démo sert à construire, tester et présenter le produit.

- Entreprise fictive de vente en ligne (chaussures et accessoires, par exemple), avec une trentaine de produits, variantes, images et stock.
- FAQ et politiques complètes (livraison, retours, paiement, horaires).
- Numéro WhatsApp de test via Wuzapi et compte sandbox de l'agrégateur de paiement.
- Jeu de **scénarios de conversation** : question de prix, rupture de stock, commande complète, modification en cours de route, demande de remise, colère, demande de responsable, client qui réécrit pendant l'attente, message en anglais, français familier, vocal, tentative d'injection, paiement échoué ou expiré.
- Le tenant est créé par un script de remplissage reproductible, jamais par du code spécifique dans le produit.

---

## 9. Mesures de succès

| Métrique | Définition | Cible initiale |
|---|---|---|
| Latence de réponse | Réception → envoi, p90 | < 10 s |
| Taux de résolution autonome | Conversations closes sans passage en `Human` | ≥ 70 % (à calibrer) |
| Taux d'escalade | Conversations passées en `Waiting` | Suivi, pas de cible rigide |
| Délai de prise en charge | Escalade → `Human` | Suivi par tenant, seuil d'alerte |
| Conversion | Conversations avec commande confirmée / conversations avec intention d'achat | Suivi |
| Paiement | Commandes `AwaitingPayment` → `Paid` | Suivi |
| Coût par conversation | Coût LLM moyen | Sous le seuil de marge de chaque palier |
| Qualité | Score sur le jeu de scénarios ; incidents de prix inventé | ≥ seuil défini ; 0 incident |
| Fiabilité | Messages perdus, doublons de paiement | 0 |

Instrumentation obligatoire dès le MVP : sans elle, aucune de ces cibles n'est mesurable.

---

## 10. Hypothèses, dépendances et contraintes

**Hypothèses**
- Les entreprises cibles vendent majoritairement par WhatsApp et acceptent le paiement par mobile money.
- Les modèles Claude (Haiku et Sonnet) gèrent correctement le français familier d'Afrique de l'Ouest ; à valider sur le jeu de scénarios.
- Un agrégateur couvrant les opérateurs mobile money visés est accessible aux tenants et à la plateforme (conditions à vérifier).

**Dépendances**
- Vérification Meta Business et accès à la WhatsApp Cloud API : à lancer en parallèle du développement.
- Accès à l'API de FedaPay (sandbox puis production).
- Disponibilité et tarification de l'API Claude.

**Contraintes**
- Wuzapi (non officiel) uniquement en développement et démonstration interne ; jamais pour des clients payants.
- WhatsApp Cloud API : fenêtre de 24 h et templates obligatoires hors fenêtre.
- Hébergement sur un VPS Linux unique au MVP (point de défaillance unique assumé).
- Budget et équipe réduits : MVP strictement borné.

---

## 11. Risques produit

| Risque | Mitigation |
|---|---|
| L'agent promet ou invente (prix, délais) | Données par tools uniquement, validation de sortie, escalade |
| Client frustré pendant l'attente d'un humain | Mode `Waiting` actif, re-notification, métrique de prise en charge |
| Quota atteint en pleine vente | Marge de tolérance, mode dégradé sans silence, alertes précoces |
| Délai ou refus Meta | Démarche lancée tôt ; développement sur Wuzapi en attendant |
| Coût LLM supérieur aux prévisions | Routage Haiku/Sonnet, plafonds de tokens, suivi par tenant |
| Configuration trop complexe pour un gérant peu technique | Modèles d'activité, bac à sable, assistant de mise en route |
| Produit dérivant vers du sur-mesure | Principe « tout est configuration », revue des demandes |

---

## 12. Questions ouvertes

| # | Question | Impact | Propriétaire / échéance |
|---|---|---|---|
| Q1 | Valeurs chiffrées des paliers Starter et Pro (nombre de conversations, prix). L'unité (conversation) et la règle de comptage sont décidées (FR-908). | FR-902, FR-903 | À calibrer avec le coût réel mesuré sur le tenant de démo |
| Q2 | Comportement exact après dépassement (marge de tolérance, mode dégradé) | FR-904 | À valider avec la proposition de §6.9 |
| Q3 | Pays cible de lancement et cadre légal de facturation (numérotation, mentions, TVA), durée légale de conservation des factures | FR-604, FR-1003 | Avant le module Orders |
| Q4 | Valeurs par défaut du mode d'attente : délai avant re-notification, inactivité humaine avant retour à l'agent | FR-507, FR-508 | À fixer en test sur le tenant de démo |
| Q5 | **Tranchée** : Blazor Server | Console | Décidé le 26 novembre 2026 |
| Q6 | **Tranchée** : FedaPay. À vérifier avant le module Payments : algorithme de signature des webhooks, politique de rejeu, comportement du sandbox, opérateurs couverts, frais | FR-701 | Ouverture de compte à lancer dès maintenant |
| Q7 | Mentions légales à afficher sur devis et factures (par tenant) | FR-604 | Avec Q3 |
| Q8 | Politique d'assouplissement par défaut des outils en `Waiting` selon le motif d'escalade | FR-503 | Avec les scénarios d'évaluation |

---

## 13. Hors périmètre et évolutions prévues (V2 et au-delà)

1. Prise de rendez-vous (calendriers, créneaux, rappels).
2. Compréhension des notes vocales (transcription) et langues locales parlées.
3. Marketing automatisé : images produits adaptées au client, vidéos publicitaires générées.
4. Canaux : Messenger, e-mail, puis TikTok si l'accès le permet.
5. Paiements : Stripe, PayPal, agrégateurs de paiement.
6. Achat de recharges en libre-service et facturation automatique des abonnements.
7. Applications mobile et desktop pour la console.
8. Recherche vectorielle (`pgvector`) pour les grands catalogues.
9. Analytique avancée et tests A/B des consignes.

---

## 14. Glossaire

| Terme | Définition |
|---|---|
| **Tenant** | Une entreprise cliente de 24Agent, avec ses données isolées. |
| **Agent** | L'IA qui répond et agit pour le tenant. |
| **Tool** | Action typée que l'agent peut déclencher (chercher le catalogue, créer une commande, etc.), toujours validée côté serveur. |
| **`Waiting`** | Mode où un humain est demandé mais n'a pas encore pris la conversation ; l'agent répond en mode restreint. |
| **`Human`** | Mode où un humain a pris la conversation ; l'agent se tait. |
| **Dossier de transfert** | Résumé et informations recueillies, préparés pour l'humain qui reprend. |
| **Bac à sable** | Environnement de test de l'agent sans canal réel. |
| **Palier** | Formule d'abonnement (Starter, Pro) avec ses quotas et limites. |
| **Top-up** | Recharge de quota achetée en complément du palier. |
| **Fenêtre de 24 h** | Période après le dernier message du client pendant laquelle WhatsApp autorise une réponse libre. |

---

## 15. Prochaines étapes

1. Relecture et validation du PRD (plus aucune question bloquante pour le plan).
2. Rédaction du **PLAN** (`03-plan.md`) : jalons, lots, ordre de construction, critères de sortie de chaque lot.
3. Lancement en parallèle des démarches externes : vérification Meta Business, ouverture de compte chez l'agrégateur retenu.
