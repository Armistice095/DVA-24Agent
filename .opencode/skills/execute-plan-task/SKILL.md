---
name: execute-plan-task
description: Réaliser une tâche du plan détaillé de 24Agent (ex. M0.5.2) de bout en bout, puis cocher le plan et écrire l'entrée de journal. À utiliser dès que l'utilisateur demande de faire, continuer ou valider une tâche ou un jalon (Mx.y.z).
---

# Exécuter une tâche du plan

## 1. Cadrer
1. Retrouve la tâche : `grep` de son identifiant dans `docs/04-plan-detaille.md`. Note le jalon, la dépendance et les critères de sortie (`CS-…`) concernés.
2. Lis uniquement les sections utiles de `docs/01-architecture.md` et `docs/02-prd.md` (exigences `FR-…` citées). Regarde les décisions `D-…` et les points `S-…` du `docs/JOURNAL.md` qui touchent la tâche.
3. Annonce en quelques lignes : approche, fichiers à créer ou modifier, tests prévus. Si un point d'architecture n'est pas tranché, pose la question.

## 2. Réaliser
1. Implémente en respectant `AGENTS.md` (règles de dépendance, tenant, idempotence).
2. Écris les tests en même temps que le code.
3. Lance `dotnet build` : 0 erreur, **0 avertissement**. Corrige la cause, ne supprime pas la règle.
4. Lance `dotnet test`. Si des tests d'intégration échouent faute de PostgreSQL ou RabbitMQ, dis-le : ne désactive aucun test. Ne démarre pas Docker sans demander.

## 3. Clore (uniquement si build et tests sont réellement verts)
1. Coche la tâche `- [x]` dans `docs/04-plan-detaille.md`. Retire les marqueurs 🟦 devenus faux. Ne coche pas un critère `CS-…` sans l'avoir prouvé par un test.
2. Lance `python tools/progress.py`.
3. Ajoute à la fin de la section « Chronologie » de `docs/JOURNAL.md`, sous le titre du jour (`### AAAA-MM-JJ`, en créer un si besoin), une entrée :

```
#### HH:MM · OpenCode · Code · Titre court
- **Quoi** : ce qui a été fait.
- **Pourquoi / détails** : choix, alternatives écartées.
- **Vérification** : commandes lancées et résultat réel (nombre de tests).
- **Références** : tâches (M0.5.2), fichiers, décisions.
```
Auteur : `OpenCode`. Heure : fuseau Africa/Porto-Novo (UTC+01:00). Chaque décision importante est aussi ajoutée au registre des décisions (nouvel ID D-xxx), avec « à confirmer par Armistice » si elle n'a pas été validée par lui. Mets à jour « Points en suspens » si un point est traité.

## 4. Rendre compte
Résume en 5 lignes maximum : fait, vérifié (commandes et résultats), non vérifié, questions ouvertes.
