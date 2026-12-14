# Distributed Messaging Lab

## Objetivo pedagógico

Persistir a deduplicação no SQL Server para que a idempotência sobreviva a reinícios do Consumer e seja partilhada entre instâncias.

## Roteiro do exercício

1. Configura `.env` com `MSSQL_SA_PASSWORD` e as credenciais do RabbitMQ, inicia os serviços com `docker compose up -d` e executa `.\Scripts\init-database.ps1`.
2. Configura `ConnectionStrings:RabbitMQLab` nos User Secrets do projeto Consumer para apontar à base de dados criada pelo script:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:RabbitMQLab" "Server=localhost,1433;Database=RabbitMQLab;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True;Encrypt=False" --project Messaging.Consumer
   ```

   Substitui `<MSSQL_SA_PASSWORD>` pelo valor local definido em `.env`.
3. Executa o Producer e o Consumer; observa os registos de processamento e a tabela de mensagens processadas.
4. Para e reinicia o Consumer, depois reenvia uma mensagem com o mesmo identificador. Confirma que a base de dados impede a repetição do efeito.
5. Compara o registo persistente com o `HashSet` do exercício 8.

## O que aprender

A chave de idempotência precisa de ser gravada de forma atómica com o efeito de negócio. Uma restrição de unicidade no banco ajuda a resolver entregas duplicadas e concorrência, mas a política de retry e as falhas entre a gravação e o ACK continuam a ser importantes.

## Perguntas para reflexão

- Como a aplicação distingue uma duplicação esperada de um erro real de SQL?
- Que invariantes precisas de garantir se o efeito de negócio e o registo de idempotência forem gravados separadamente?

Neste exercício, `Messaging.Producer` publica encomendas com identificadores estáveis e `Messaging.Consumer` usa SQL Server para persistir o processamento idempotente, em conjunto com a topologia de retry/DLQ.

## Requisitos

- .NET SDK 11
- Docker com Docker Compose

## Configuração local

O `appsettings.json` de cada aplicativo contém configurações não sensíveis, como host, porta e nome da fila. `appsettings.Development.json` mostra os campos de usuário e senha com placeholders; os valores reais devem ser armazenados localmente com [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), que substituem esses placeholders no ambiente de desenvolvimento.

O Docker Compose lê as credenciais do RabbitMQ de um arquivo `.env` local, que não deve ser commitado:

```powershell
Copy-Item .env.example .env
notepad .env
```

Edite `.env` e defina um usuário e uma senha locais. Em seguida, grave os mesmos valores nos User Secrets dos dois projetos:

```powershell
dotnet user-secrets set "RabbitMq:UserName" "lab_user" --project Messaging.Consumer
dotnet user-secrets set "RabbitMq:Password" "sua-senha-local" --project Messaging.Consumer
dotnet user-secrets set "RabbitMq:UserName" "lab_user" --project Messaging.Producer
dotnet user-secrets set "RabbitMq:Password" "sua-senha-local" --project Messaging.Producer
```

Substitua `lab_user` e `sua-senha-local` pelos mesmos valores configurados em `.env`. User Secrets são para desenvolvimento local; não são criptografados e não devem ser usados como cofre de produção.

O Compose usa essas variáveis para inicializar o RabbitMQ somente quando o volume de dados está vazio. Se você já tiver um volume criado, alterar `.env` não troca as credenciais existentes; use as credenciais atuais ou altere o usuário no próprio RabbitMQ. `docker compose down` preserva os dados.

## Executar

1. Inicie o RabbitMQ:

   ```powershell
   docker compose up -d
   ```

2. Em um terminal, inicie o consumidor:

   ```powershell
   dotnet run --project Messaging.Consumer
   ```

3. Em outro terminal, publique uma mensagem:

   ```powershell
   dotnet run --project Messaging.Producer
   ```

O consumidor permanece ativo até pressionar Enter. O RabbitMQ usa a porta `5672`; sua interface de gerenciamento está em [http://localhost:15672](http://localhost:15672). Use o usuário e a senha definidos em `.env`.

Para parar o RabbitMQ, execute:

```powershell
docker compose down
```

## Estrutura

- `Messaging.Producer/`: aplicativo que publica mensagens.
- `Messaging.Consumer/`: aplicativo que consome mensagens.
- `docker-compose.yaml`: serviço RabbitMQ e armazenamento persistente.
- `DistributedMessagingLab.slnx`: solução .NET.
