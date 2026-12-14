# Distributed Messaging Lab

## Objetivo pedagógico

Observar o padrão competing consumers: vários workers consomem da mesma fila `orders.work`, e cada mensagem é entregue a um worker, não a todos.

## Roteiro do exercício

1. Inicia dois Consumers em terminais diferentes, passando nomes distintos, por exemplo `dotnet run --project Messaging.Consumer -- worker-a` e `dotnet run --project Messaging.Consumer -- worker-b`.
2. Publica várias mensagens com o Producer e compara os registos dos workers.
3. Experimenta adicionar um pequeno atraso ao processamento de um worker e observa a distribuição.
4. Considera o efeito de `autoAck: true`: a mensagem é considerada entregue antes de o processamento estar protegido por uma confirmação manual.

## O que aprender

Uma fila partilhada aumenta a capacidade de processamento através de concorrência e distribuição de carga. Neste exemplo, `autoAck` está ativo; a branch seguinte introduz ACK/NACK manuais e QoS para controlar melhor a entrega.

## Perguntas para reflexão

- Porque é que duas filas separadas produziriam cópias em vez de repartir o trabalho?
- Como ajudaria `prefetch` quando os workers demoram tempos diferentes?

Neste exercício, `Messaging.Producer` envia trabalho para a fila `orders.work` e várias instâncias de `Messaging.Consumer` partilham essa fila para processar mensagens em concorrência.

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
