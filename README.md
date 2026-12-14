# Distributed Messaging Lab

## Objetivo pedagógico: Transactional Outbox

Aprender a evitar a falha de dual-write: a encomenda e o evento a publicar são gravados na mesma transação SQL; um processo separado publica os eventos pendentes no RabbitMQ.

## Caminho da mensagem

1. `Messaging.Producer` grava a encomenda e o respetivo registo em `OutboxMessages` na mesma transação.
2. `Messaging.OutboxPublisher` procura eventos pendentes e publica-os no exchange direct `orders.main.exchange`, com a routing key `orders.process`.
3. `Messaging.Consumer` processa a mensagem e usa o seu repositório SQL para evitar repetir o efeito quando ocorre uma entrega duplicada.

## Roteiro do exercício

1. Prepara RabbitMQ, SQL Server e as tabelas seguindo a configuração abaixo.
2. Inicia o Consumer e o OutboxPublisher; depois executa o Producer para criar uma encomenda.
3. Confirma que o evento passa de pendente a publicado e que o Consumer processa a mensagem.
4. Repete com o OutboxPublisher parado: a encomenda e o evento devem ficar gravados, e o publisher deve enviá-lo quando voltar a iniciar.
5. Considera uma falha depois da confirmação do RabbitMQ, mas antes de atualizar o estado SQL. O evento pode ser publicado novamente; a entrega é pelo menos uma vez, pelo que o Consumer precisa de ser idempotente.

## Perguntas para reflexão

- Que falha pode perder eventos se a aplicação gravar a encomenda e publicar diretamente no RabbitMQ?
- Porque é que Outbox evita perder o evento, mas não garante entrega exatamente uma vez?
- Como impedirias duas instâncias do publisher de reservarem simultaneamente o mesmo evento?

Projeto de exemplo com três aplicativos .NET, SQL Server e RabbitMQ:

- **Messaging.Producer** grava a encomenda e o evento Outbox na mesma transação SQL.
- **Messaging.OutboxPublisher** publica eventos pendentes no RabbitMQ.
- **Messaging.Consumer** processa os eventos e regista os identificadores processados.

## Requisitos

- .NET SDK 11
- Docker com Docker Compose
- SQL Server com as tabelas necessárias em cada base de dados

O Producer e o OutboxPublisher devem usar a mesma base de dados. O Consumer
precisa de uma base separada: ambos inserem em `dbo.Orders`, pelo que usar
a mesma base causa uma violação de chave no processamento do Consumer.
A base do Producer requer `Orders` e `OutboxMessages`; a do Consumer requer
`Orders` e `ProcessedMessages`. Os scripts em `Database\Scripts` usam o nome
`RabbitMQLab`, pelo que devem ser adaptados à configuração escolhida.

## Configuração local

O `appsettings.json` de cada aplicativo contém configurações não sensíveis e placeholders para credenciais. Os valores locais ficam em `appsettings.Development.json`, ignorado pelo Git e não compartilhado com outros desenvolvedores.

O Docker Compose lê as credenciais do RabbitMQ de um arquivo `.env` local, que não deve ser commitado:

```powershell
Copy-Item .env.example .env
notepad .env
```

Edite `.env` e defina um usuário e uma senha locais. Se os arquivos de desenvolvimento ainda não existirem, crie-os a partir dos modelos:

```powershell
Copy-Item Messaging.Consumer\appsettings.json Messaging.Consumer\appsettings.Development.json
Copy-Item Messaging.Producer\appsettings.json Messaging.Producer\appsettings.Development.json
Copy-Item Messaging.OutboxPublisher\appsettings.json Messaging.OutboxPublisher\appsettings.Development.json
```

Em cada arquivo de desenvolvimento, substitua os placeholders pelas credenciais locais do RabbitMQ e, quando necessário, pela conexão do SQL Server. Os valores em [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), caso configurados, têm prioridade sobre esses arquivos. Nem os arquivos locais nem User Secrets são cofres de produção.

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

3. Em outro terminal, inicie o publisher:

   ```powershell
   dotnet run --project Messaging.OutboxPublisher
   ```

4. Em outro terminal, crie uma encomenda:

   ```powershell
   dotnet run --project Messaging.Producer
   ```

O consumidor permanece ativo até pressionar Enter. O RabbitMQ usa a porta `5672`; sua interface de gerenciamento está em [http://localhost:15672](http://localhost:15672). Use o usuário e a senha definidos em `.env`.

O publisher declara `orders.main.exchange` como exchange direct durável e
publica com a routing key `orders.process`. A topologia e o intervalo de polling
de cinco segundos estão definidos no código; as entradas `Exchange`, `RoutingKey`
e `Outbox` do arquivo de configuração não são usadas. O Consumer deve iniciar
para criar a fila e o binding; sem uma fila correspondente, a publicação
obrigatória falha e a mensagem permanece pendente.

Cada mensagem pendente é reservada numa transação SQL durante a publicação.
O publisher espera até 30 segundos pela confirmação e só depois marca a
mensagem como publicada. Em caso de falha, regista o erro e tenta novamente
sem limite; enquanto a mensagem mais antiga continuar a falhar, uma instância
pode não avançar para as seguintes. Uma falha após a confirmação e antes do
commit SQL pode causar nova publicação: a entrega é pelo menos uma vez e
depende da idempotência do Consumer, não de uma garantia de processamento.

Para parar o RabbitMQ, execute:

```powershell
docker compose down
```

## Estrutura

- `Messaging.Producer/`: aplicativo que grava encomendas e eventos Outbox.
- `Messaging.OutboxPublisher/`: serviço que publica eventos pendentes.
- `Messaging.Consumer/`: aplicativo que consome mensagens.
- `docker-compose.yaml`: serviço RabbitMQ e armazenamento persistente.
- `DistributedMessagingLab.slnx`: solução .NET.
