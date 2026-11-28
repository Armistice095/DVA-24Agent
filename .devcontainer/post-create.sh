#!/usr/bin/env bash
# Exécuté une fois à la création du Codespace. Ne doit jamais bloquer la création : tout échec est signalé, pas fatal.
set -uo pipefail
cd "$(dirname "$0")/.."

echo "==> SDK .NET"
dotnet --version

echo "==> Restauration des paquets"
dotnet restore Agent24.sln || echo "!! restore en échec : relancer 'dotnet restore' à la main."

echo "==> Attente de PostgreSQL"
for i in $(seq 1 60); do
  if (exec 3<>/dev/tcp/postgres/5432) 2>/dev/null; then ready=1; break; fi
  sleep 2
done
if [ "${ready:-0}" != "1" ]; then
  echo "!! PostgreSQL ne répond pas : vérifier 'docker ps' puis lancer db:migrate à la main."
  exit 0
fi

echo "==> Schémas des modules (db:migrate, rejouable)"
dotnet run --project src/Hosts/Agent24.Api -- db:migrate || echo "!! db:migrate en échec : voir le message ci-dessus."

cat <<'MSG'

Prêt. Prochaines étapes :
  export AGENT24_SEED_PASSWORD='choisis-un-mot-de-passe'
  dotnet run --project src/Hosts/Agent24.Api -- db:seed      # tenant de démo, owner@24agent.local
  dotnet run --project src/Hosts/Agent24.Api                 # API sur le port 5080 (onglet Ports)
  dotnet run --project src/Hosts/Agent24.Worker              # dans un second terminal
  dotnet test                                                # tests d'intégration inclus
MSG
