# Distributed Messaging Lab

## Objetivo pedagógico

Aprender a usar um exchange `topic` para encaminhar eventos através de routing keys compostas por palavras separadas por pontos e bindings com padrões.

## Roteiro do exercício

1. Lê a lista de eventos e routing keys em `Messaging.Producer/Program.cs`.
2. Compara-a com as subscrições e padrões de binding em `Messaging.Consumer/Program.cs`.
3. Executa os dois projetos e regista que filas recebem cada evento.
4. Experimenta `*` (uma palavra) e `#` (zero ou mais palavras) nos bindings. Prevê o resultado antes de publicar e depois confirma-o.

## O que aprender

O Producer escolhe a routing key do evento, mas não conhece as filas. O exchange compara essa chave com cada binding; uma alteração ao padrão pode alargar ou restringir as subscrições sem alterar o Producer.

## Perguntas para reflexão

- Como subscreverias todos os eventos de um domínio, mas apenas uma ação de outro?
- Que risco de manutenção existe quando os produtores e subscritores não partilham uma convenção de nomes?

Neste exercício, `Messaging.Producer` publica eventos no exchange `orders.topic.exchange` com routing keys compostas; `Messaging.Consumer` cria filas e bindings com padrões para subscrever os eventos pretendidos.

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
