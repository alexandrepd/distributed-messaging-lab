# Distributed Messaging Lab

## Objetivo pedagógico

Implementar uma política de retry controlada com uma fila temporizada e encaminhar mensagens que excedem o limite para uma dead-letter queue (DLQ).

## Roteiro do exercício

1. Segue a topologia em `Messaging.Consumer/Program.cs`: exchange principal, exchange de retry e dead-letter exchange.
2. Executa o Producer e observa o processamento normal.
3. Provoca um erro de processamento. A aplicação permite até três tentativas; entre tentativas, a fila de retry aguarda cinco segundos antes de encaminhar a mensagem para a fila principal.
4. Após a última falha, confirma que a mensagem é enviada para `orders.dead` em vez de entrar num ciclo infinito.
5. Inspeciona os headers `x-retry-count` para acompanhar a tentativa.

## O que aprender

O Consumer publica a cópia para retry antes de rejeitar a entrega original. A fila de retry usa TTL e dead-letter routing para agendar a nova tentativa. Uma DLQ preserva mensagens que precisam de inspeção, em vez de as abandonar silenciosamente.

## Perguntas para reflexão

- Como mudarias o intervalo para aplicar backoff progressivo?
- O que deve acontecer operacionalmente às mensagens acumuladas na DLQ?

Neste exercício, `Messaging.Producer` publica eventos de encomenda e `Messaging.Consumer` aplica até três tentativas, com intervalo de cinco segundos, antes de encaminhar falhas finais para `orders.dead`.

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
