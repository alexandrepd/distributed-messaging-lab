# Distributed Messaging Lab

Este repositório é um laboratório progressivo de mensageria com RabbitMQ e .NET. A branch `main` contém o ponto de partida: um Producer envia pedidos para uma fila e um Consumer recebe e apresenta as mensagens.

Os exemplos pedagógicos estão separados por branch. Para explorar um exercício, mude para a branch indicada e leia o README dessa branch:

| Branch | Conceito |
| --- | --- |
| [`exercicio-2-direct-exchange-routing-keys`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-2-direct-exchange-routing-keys) | Exchange `direct` e encaminhamento por routing key |
| [`exercicio-3-fanout-exchange`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-3-fanout-exchange) | Exchange `fanout` e difusão para várias filas |
| [`exercicio-4-topic-exchange`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-4-topic-exchange) | Exchange `topic` e padrões de subscrição |
| [`exercicio-5-Compenting-consumers`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-5-Compenting-consumers) | Workers concorrentes a partilhar uma work queue |
| [`exercicio-6-Manual-ACK-NACK-Reject`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-6-Manual-ACK-NACK-Reject) | Confirmações manuais, rejeição e requeue |
| [`exercicio-7-RetryPattern-DL`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-7-RetryPattern-DL) | Retry, dead-letter exchange e fila de mensagens mortas |
| [`exercicio-8-Idempotency`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-8-Idempotency) | Idempotência com memória do processo |
| [`exercicio-9-Idempotency-SQLServer`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-9-Idempotency-SQLServer) | Idempotência persistente com SQL Server |
| [`exercicio-10-Transactional-Outbox`](https://github.com/alexandrepd/distributed-messaging-lab/tree/exercicio-10-Transactional-Outbox) | Transactional Outbox: gravação transacional e publicação de eventos pendentes |

## Como usar o laboratório

1. Comece por esta branch e execute o fluxo Producer → RabbitMQ → Consumer.
2. Escolha um exercício na tabela e mude de branch com `git switch <nome-da-branch>`.
3. Leia o objetivo e o roteiro do README do exercício antes de executar.
4. Compare a topologia, as mensagens e o comportamento observável com o exercício anterior.

Cada exercício reutiliza o mesmo cenário de encomendas para tornar visível a diferença introduzida no padrão de mensageria.

Projeto de exemplo com dois aplicativos .NET que trocam mensagens por uma fila RabbitMQ:

- **Messaging.Producer** publica uma mensagem de pedido na fila `orders`.
- **Messaging.Consumer** recebe e exibe as mensagens dessa fila.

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

## Integração contínua

O GitHub Actions restaura e compila a solução da branch em cada push e pull
request. O workflow não inicia o RabbitMQ nem executa testes de integração.

## Estrutura

- `Messaging.Producer/`: aplicativo que publica mensagens.
- `Messaging.Consumer/`: aplicativo que consome mensagens.
- `docker-compose.yaml`: serviço RabbitMQ e armazenamento persistente.
- `DistributedMessagingLab.slnx`: solução .NET.
