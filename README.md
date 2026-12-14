# Distributed Messaging Lab

## Objetivo pedagógico

Demonstrar idempotência no Consumer: receber a mesma mensagem mais de uma vez não deve repetir o efeito do processamento.

## Roteiro do exercício

1. Executa o Producer, que envia cópias com o mesmo `MessageId`.
2. Observa no Consumer que a primeira cópia é processada e as seguintes são reconhecidas como duplicadas.
3. Confirma que as cópias duplicadas também recebem ACK; sem isso, poderiam voltar à fila e ser entregues repetidamente.
4. Reinicia o Consumer e publica novamente. A estrutura `HashSet` é apenas memória do processo, por isso o histórico de IDs começa vazio.

## O que aprender

O `MessageId` identifica a operação para a lógica da aplicação, mas RabbitMQ não elimina duplicados automaticamente. A deduplicação em memória é útil para compreender o padrão, mas não é durável nem partilhada entre múltiplas instâncias.

## Perguntas para reflexão

- O que acontece se duas instâncias processarem a mesma mensagem ao mesmo tempo?
- Que armazenamento persistente poderia substituir o `HashSet` para sobreviver a reinícios?

Neste exercício, `Messaging.Producer` envia cópias com o mesmo identificador e `Messaging.Consumer` usa um `HashSet` em memória para reconhecer duplicados, mantendo também a topologia de retry/DLQ.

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
