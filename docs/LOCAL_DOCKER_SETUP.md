# Ambiente local do FinTrack 2.0

Execute na raiz da API do FinTrack 2.0. O arquivo adicional usa o frontend vizinho `../fintrack-web-2.0`. A composição mantém o PostgreSQL numa rede interna e publica API e frontend apenas em loopback.

```sh
docker compose --env-file .env.example -p fintrack-v2 -f docker-compose.yml -f compose.fintrack-2.yml up --build -d --wait
docker compose --env-file .env.example -p fintrack-v2 -f docker-compose.yml -f compose.fintrack-2.yml ps
docker compose --env-file .env.example -p fintrack-v2 -f docker-compose.yml -f compose.fintrack-2.yml logs --tail=80
```

Use `http://localhost:18000` para a interface e `http://localhost:18080/swagger` para a API. A API aplica as migrations depois que o PostgreSQL está saudável. O volume `fintrack-v2_fintrack_postgres_data` persiste dados. Use o mesmo arquivo de ambiente a cada execução enquanto reutilizar esse volume. As senhas do arquivo de exemplo são para desenvolvimento local. Para habilitar um provedor, use um arquivo local ignorado pelo Git e forneça-o com `--env-file`. Use outro nome de projeto para uma validação de primeira inicialização com PostgreSQL vazio.

```sh
FINTRACK_TEST_URL=http://127.0.0.1:18080 python3 -m unittest discover -s tests/integration -p 'test_investments.py' -v
dotnet test
```

Na raiz do frontend, execute `npm ci`, `npm run lint`, `npm test -- --maxWorkers=2` e `npm run build`. Para parar sem remover o volume, execute `docker compose -p fintrack-v2 -f docker-compose.yml -f compose.fintrack-2.yml stop`.
