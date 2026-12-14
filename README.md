# Distributed Messaging Lab

## Objetivo pedagógico

Explorar o exchange `fanout`: cada mensagem é difundida para todas as filas ligadas ao exchange, sem seleção por routing key.

## Roteiro do exercício

1. No Consumer, identifica as filas criadas para os serviços e confirma que cada uma está ligada a `orders.fanout.exchange`.
2. Inicia o Consumer e o Producer. Observa que a mensagem publicada uma vez aparece nos diferentes consumidores/serviços.
3. Desliga um serviço, publica outra mensagem e compara o resultado com a durabilidade e as declarações das filas.
4. Altera temporariamente a routing key da publicação. Confirma que o tipo `fanout` não a usa para escolher as filas.

## O que aprender

Uma fila por subscrição permite que vários serviços independentes recebam uma cópia. Se vários consumers partilharem a mesma fila, eles competem pela mensagem em vez de receberem cópias individuais.

## Perguntas para reflexão

- Como adicionarias um novo serviço interessado em todos os eventos?
- Quando seria melhor escolher `direct` ou `topic` em vez de `fanout`?

Neste exercício, `Messaging.Producer` publica no exchange `orders.fanout.exchange`; `Messaging.Consumer` cria filas de serviço ligadas ao exchange. Cada fila recebe uma cópia da mensagem publicada.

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
