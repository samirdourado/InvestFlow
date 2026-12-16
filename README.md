# InvestFlow

API de **ordens de investimento** (compra e venda de ações e FIIs) construída com **ASP.NET Core (.NET 10)**, **PostgreSQL**, **Entity Framework Core** e **RabbitMQ**.

O projeto simula o fluxo de uma corretora: o cliente envia uma ordem, a API a registra e responde na hora (`202 Accepted`), e o processamento acontece de forma **assíncrona** por meio de mensageria. Cada etapa publica eventos que podem ser consumidos por diferentes partes do sistema, como execução e notificação.

> Projeto de estudo criado para praticar arquitetura de back-end com .NET: injeção de dependência, persistência com EF Core, mensageria (fila e tópico), testes unitários e boas práticas de configuração.
>
> Desenvolvido com o auxílio de **inteligência artificial** como tutora técnica. Veja [Uso de inteligência artificial](#uso-de-inteligência-artificial).

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-4-FF6600?logo=rabbitmq&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)

---

## Sumário

- [Funcionalidades](#funcionalidades)
- [Arquitetura](#arquitetura)
- [Tecnologias](#tecnologias)
- [Pré-requisitos](#pré-requisitos)
- [Como rodar o projeto](#como-rodar-o-projeto)
- [Endpoints](#endpoints)
- [Mensageria (RabbitMQ)](#mensageria-rabbitmq)
- [Testes](#testes)
- [Estrutura de pastas](#estrutura-de-pastas)
- [Decisões técnicas](#decisões-técnicas)
- [Solução de problemas](#solução-de-problemas)
- [Próximos passos](#próximos-passos)
- [Uso de inteligência artificial](#uso-de-inteligência-artificial)
- [Licença](#licença)

---

## Funcionalidades

- **Ativos**: consulta de ativos (ações e FIIs) cadastrados no banco.
- **Ordens**: criação de ordens de compra e venda, com validação automática dos dados de entrada.
- **Processamento assíncrono**: a ordem nasce como `Pending` e é executada em segundo plano por um consumidor do RabbitMQ, passando para `Executed`.
- **Eventos**: `order.created` e `order.executed` são publicados num exchange do tipo *topic*, permitindo que vários consumidores reajam ao mesmo evento.
- **Notificações**: um consumidor independente recebe todos os eventos de ordem e registra notificações para o cliente.

---

## Arquitetura

```mermaid
flowchart LR
    C[Cliente] -->|POST /orders| API[InvestFlow API]
    API -->|INSERT Pending| DB[(PostgreSQL)]
    API -->|order.created| EX{{Exchange topic<br/>investflow.orders}}

    EX -->|binding: order.created| Q1[[orders.execution]]
    EX -->|binding: order.*| Q2[[orders.notifications]]

    Q1 --> EXE[OrderExecutionConsumer]
    Q2 --> NOT[OrderNotificationConsumer]

    EXE -->|UPDATE Executed| DB
    EXE -->|order.executed| EX
```

**Fluxo de uma ordem:**

1. O cliente envia `POST /orders`.
2. A API valida os dados, busca o preço do ativo, salva a ordem como **`Pending`** e responde **`202 Accepted`**.
3. A API publica o evento **`order.created`** no exchange `investflow.orders`.
4. O **consumidor de execução** recebe o evento, executa a ordem (simulando o envio à bolsa), atualiza o status para **`Executed`** e publica **`order.executed`**.
5. O **consumidor de notificação** recebe os dois eventos (`order.*`) e notifica o cliente.

---

## Tecnologias

| Tecnologia | Uso |
|---|---|
| .NET 10 / ASP.NET Core | Web API com controllers |
| Entity Framework Core 10 | ORM, migrations e seed de dados |
| PostgreSQL 17 | Banco de dados relacional |
| RabbitMQ 4 | Mensageria (exchange topic, filas duráveis, ack manual) |
| Docker Compose | Infraestrutura local (PostgreSQL e RabbitMQ) |
| xUnit | Framework de testes |
| Moq | Mocks nos testes unitários |
| EF Core InMemory | Banco em memória para os testes |

---

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [Git](https://git-scm.com/)
- Ferramenta do EF Core (versão 10):

```bash
dotnet tool install --global dotnet-ef --version "10.*"
```

---

## Como rodar o projeto

### 1. Clonar o repositório

```bash
git clone https://github.com/samirdourado/InvestFlow.git
cd InvestFlow
```

### 2. Criar o arquivo `.env`

Copie o modelo e preencha as senhas:

```bash
cp .env.example .env
```

```env
POSTGRES_DB=investflow
POSTGRES_PORT=5433
POSTGRES_USER=investflow
POSTGRES_PASSWORD=sua_senha_do_banco

RABBITMQ_USER=investflow
RABBITMQ_PASSWORD=sua_senha_do_rabbit
```

> O `.env` está no `.gitignore` e **nunca** deve ser commitado.
> A porta `5433` evita conflito com um PostgreSQL que esteja instalado localmente na porta padrão `5432`.

### 3. Subir a infraestrutura (PostgreSQL e RabbitMQ)

```bash
docker compose up -d
docker ps
```

Devem aparecer dois containers com status `Up`:

| Container | Portas |
|---|---|
| `investflow-db` | `5433 → 5432` (PostgreSQL) |
| `investflow-rabbit` | `5672` (AMQP) e `15672` (painel web) |

### 4. Configurar os segredos da aplicação

As credenciais ficam no **User Secrets** do .NET, fora da pasta do projeto. Use os **mesmos valores do `.env`**:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" 'Host=localhost;Port=5433;Database=investflow;Username=investflow;Password=sua_senha_do_banco'

dotnet user-secrets set "RabbitMq:Password" 'sua_senha_do_rabbit'
```

> Use **aspas simples** no Git Bash: caracteres como `$`, `!` e `*` dentro de aspas duplas podem ser interpretados pelo terminal e alterar a senha.

As demais configurações do RabbitMQ (host, porta e usuário) estão no `appsettings.json`.

### 5. Criar o banco de dados

```bash
dotnet ef database update
```

Esse comando cria as tabelas `Assets` e `Orders` e insere os ativos iniciais (seed): `MXRF11`, `HGLG11`, `PETR4` e `ITSA4`.

### 6. Rodar a API

```bash
dotnet watch
```

A API sobe em **http://localhost:5118**. Os consumidores do RabbitMQ sobem junto com ela, e o terminal mostra:

```
[orders.execution] Consumidor conectado. Bindings: order.created
[orders.notifications] Consumidor conectado. Bindings: order.*
```

O painel do RabbitMQ fica em **http://localhost:15672** (usuário e senha do `.env`).

---

## Endpoints

### Ativos

| Método | Rota | Descrição | Respostas |
|---|---|---|---|
| `GET` | `/assets` | Lista todos os ativos | `200` |
| `GET` | `/assets/{ticker}` | Busca um ativo pelo ticker (não diferencia maiúsculas) | `200`, `404` |

### Ordens

| Método | Rota | Descrição | Respostas |
|---|---|---|---|
| `POST` | `/orders` | Cria uma ordem de compra ou venda | `202`, `400` |
| `GET` | `/orders` | Lista as ordens (mais recentes primeiro) | `200` |
| `GET` | `/orders/{id}` | Busca uma ordem pelo Id | `200`, `404` |

#### Exemplo: criar uma ordem

```http
POST /orders
Content-Type: application/json

{
  "ticker": "MXRF11",
  "side": "Buy",
  "quantity": 100
}
```

Resposta **`202 Accepted`**, com o header `Location` apontando para `GET /orders/{id}`:

```json
{
  "id": "01a262c3-3a47-78a1-97f8-0b92554db6ab",
  "ticker": "MXRF11",
  "side": "Buy",
  "quantity": 100,
  "price": 9.85,
  "status": "Pending",
  "createdAt": "2026-12-11T01:41:31.335972Z",
  "executedAt": null,
  "total": 985.00
}
```

Cerca de 2 segundos depois, `GET /orders/{id}` retorna a mesma ordem com `"status": "Executed"` e `executedAt` preenchido.

**Regras de validação:**

- `ticker`: obrigatório, até 10 caracteres, e precisa existir na tabela de ativos.
- `side`: obrigatório, `Buy` ou `Sell`.
- `quantity`: entre `1` e `1.000.000`.
- O **preço** e o **status** são definidos pelo servidor, nunca pelo cliente.

### Testando os endpoints

**Postman:** a coleção com todas as requisições está em `postman/InvestFlow.postman_collection.json`.

1. No Postman, clique em **Import** e selecione o arquivo (ou arraste-o para a janela).
2. A coleção usa a variável `baseUrl`, com o valor `http://localhost:5118`. Se a sua API rodar em outra porta, altere em **InvestFlow → Variables**.
3. Com a API rodando, execute as requisições.

**VS Code:** o arquivo `InvestFlow.http` contém os mesmos exemplos (use a extensão **REST Client**).

---

## Mensageria (RabbitMQ)

### Topologia

| Elemento | Nome | Tipo / binding |
|---|---|---|
| Exchange | `investflow.orders` | `topic`, durável |
| Fila | `orders.execution` | binding `order.created` |
| Fila | `orders.notifications` | binding `order.*` |

| Evento (routing key) | Publicado por | Consumido por |
|---|---|---|
| `order.created` | API (`OrderService`) | Execução e Notificação |
| `order.executed` | `OrderExecutionConsumer` | Notificação |

### Garantias de confiabilidade

- **Filas duráveis e mensagens persistentes**: sobrevivem a um reinício do RabbitMQ.
- **Ack manual**: a mensagem só é confirmada **depois** que o processamento é salvo no banco. Se a aplicação cair no meio, a mensagem volta para a fila.
- **Nack**: mensagens malformadas são descartadas (`requeue: false`); erros temporários devolvem a mensagem à fila (`requeue: true`).
- **Idempotência**: se a mesma mensagem chegar duas vezes, a ordem não é executada de novo (só ordens `Pending` são processadas).
- **Prefetch 1**: cada consumidor processa uma mensagem por vez.
- **Reconexão automática**: se o RabbitMQ estiver fora do ar quando a API subir, os consumidores tentam de novo a cada 5 segundos, sem derrubar a aplicação.

### Testando o roteamento por tópico

No painel do RabbitMQ, abra **Exchanges → `investflow.orders` → Publish message** e publique com a routing key `order.cancelled`. Só o consumidor de **notificação** reage, porque o binding `order.*` aceita qualquer evento de ordem, enquanto a execução escuta apenas `order.created`.

---

## Testes

O projeto `tests/InvestFlow.Tests` contém testes unitários do `OrderService`.

```bash
dotnet test tests/InvestFlow.Tests
```

### O que é testado

| Teste | O que garante |
|---|---|
| `CreateAsync_ComTickerExistente_SalvaOrdemPendenteComPrecoDoAtivo` | A ordem é salva como `Pending`, com o preço vindo do ativo |
| `CreateAsync_ComTickerInexistente_RetornaNullENaoPublica` | Ticker inválido não cria ordem nem publica evento |
| `CreateAsync_ComTickerExistente_PublicaEventoOrderCreated` | O evento é publicado no exchange e na routing key corretos |
| `CreateAsync_QuandoRabbitMqFalha_AindaRetornaOrdemSalva` | Uma falha no broker não derruba a requisição nem perde a ordem |
| `CreateAsync_NormalizaOTicker` (Theory, 3 casos) | `mxrf11`, ` MXRF11 ` e `Mxrf11` encontram o mesmo ativo |
| `GetByIdAsync_ComIdExistente_RetornaOrdem` | A busca por Id retorna a ordem criada |
| `GetByIdAsync_ComIdInexistente_RetornaNull` | Id desconhecido retorna `null` |

### Abordagem

- **Moq** substitui o `IMessagePublisher`: os testes verificam **se** e **com quais dados** o evento foi publicado, sem precisar de um RabbitMQ real.
- **EF Core InMemory** substitui o PostgreSQL. Cada teste usa um banco com nome único, sem interferência entre os testes.
- Os testes seguem o padrão **AAA** (Arrange, Act, Assert) e a nomenclatura `Metodo_Cenario_ResultadoEsperado`.

> O banco InMemory não é relacional: não valida índices únicos nem a tradução de LINQ para SQL. Para esses cenários, o próximo passo são testes de integração com **Testcontainers**.

---

## Estrutura de pastas

```
InvestFlow/
├── Controllers/            # Endpoints HTTP (AssetsController, OrdersController)
├── Data/                   # AppDbContext (mapeamento e seed)
├── Dtos/                   # Dados de entrada da API (CreateOrderRequest)
├── Messaging/              # RabbitMQ: publisher, consumidores, mensagens e topologia
├── Migrations/             # Histórico de migrations do EF Core
├── Models/                 # Entidades e enums (Asset, Order, OrderSide, OrderStatus)
├── postman/                # Coleção do Postman para importar
├── Services/               # Regras de negócio (AssetService, OrderService)
├── tests/
│   └── InvestFlow.Tests/   # Testes unitários (xUnit + Moq)
├── docker-compose.yml      # PostgreSQL e RabbitMQ
├── .env.example            # Modelo das variáveis de ambiente
├── appsettings.json        # Configurações sem segredos
├── InvestFlow.http         # Requisições de exemplo
└── Program.cs              # Injeção de dependência e pipeline HTTP
```

---

## Decisões técnicas

| Decisão | Motivo |
|---|---|
| `202 Accepted` no `POST /orders` | A ordem é aceita, mas executada de forma assíncrona |
| DTO de entrada (`CreateOrderRequest`) | O cliente só envia o que pode decidir; preço e status são do servidor |
| `decimal` para valores monetários | Evita erros de arredondamento de `double`/`float` |
| `Guid.CreateVersion7()` como Id | Id gerado antes de ir ao banco e ordenado por tempo (melhor para índices) |
| Enums salvos como texto | Legíveis no banco e no JSON, e não quebram se a ordem do enum mudar |
| `AsNoTracking` nas consultas de leitura | Melhor performance quando não há alteração |
| Normalização do ticker antes da consulta | `string.Equals` com `IgnoreCase` não é traduzido para SQL pelo EF Core |
| DbContext e services **Scoped**; publisher **Singleton** | Um DbContext por requisição; uma única conexão com o RabbitMQ |
| `IServiceScopeFactory` nos consumidores | Consumidores são Singleton e precisam criar um escopo para usar o DbContext |
| Classe base `RabbitMqConsumerBase` | *Template Method*: conexão, bindings e ack/nack ficam num só lugar |
| `IMessagePublisher` como abstração | O `OrderService` não depende do RabbitMQ e pode ser testado com mocks |
| User Secrets e `.env` | Nenhuma senha no código ou no repositório |
| Pacotes fixados na versão 10.x | Compatibilidade com o .NET 10 (LTS) |

### Limitação conhecida: *dual write*

A API salva a ordem no banco e, em seguida, publica o evento no RabbitMQ. Se a publicação falhar, a ordem fica `Pending` sem ser processada. A solução planejada é o **Outbox Pattern**: gravar o evento numa tabela na mesma transação da ordem e publicá-lo por um processo em segundo plano.

---

## Solução de problemas

**`autenticação do tipo senha falhou` (mensagem em português) ao rodar `dotnet ef database update`**
A conexão está chegando num PostgreSQL instalado no Windows, e não no container. O PostgreSQL da imagem Docker responde em inglês. Use outra porta no `.env` (por exemplo, `5433`) e ajuste a connection string.

**Mudei usuário ou senha no `.env` e o login continua falhando**
PostgreSQL e RabbitMQ só leem essas variáveis na **primeira inicialização**; depois, os dados ficam gravados no volume. Em ambiente de estudo, recrie o volume:

```bash
docker compose down
docker volume ls                      # encontre o volume (ex.: investflow_rabbitmq-data)
docker volume rm <nome-do-volume>
docker compose up -d
```

> `docker compose down -v` apaga **todos** os volumes do projeto, inclusive o banco.

**`Exception while reading from stream` ou `recusou ativamente`**
Confira o mapeamento de portas no `docker ps`. O formato é sempre `PORTA_DO_PC:PORTA_DO_CONTAINER`, e o PostgreSQL escuta na `5432` **dentro** do container: o correto é `0.0.0.0:5433->5432/tcp`.

**`NU1202: ... não é compatível com net10.0` ao instalar pacotes**
A versão mais recente do pacote exige um .NET mais novo. Fixe a versão 10: `dotnet add package <Pacote> --version "10.*"`.

**Comandos com `/` falhando no Git Bash (ex.: `rabbitmqctl set_permissions -p /`)**
O Git Bash converte argumentos que começam com `/` em caminhos do Windows. Prefixe o comando com `MSYS_NO_PATHCONV=1`.

---

## Próximos passos

- [ ] Separar em microsserviços: `InvestFlow.Api`, `InvestFlow.Worker` e `InvestFlow.Contracts`
- [ ] Dockerfile da API e do Worker
- [ ] Central Package Management (`Directory.Packages.props`)
- [ ] Outbox Pattern para eliminar o *dual write*
- [ ] Dead Letter Queue com limite de tentativas
- [ ] Testes de integração com Testcontainers
- [ ] Front-end em React + TypeScript para acompanhar as ordens

---

## Uso de inteligência artificial

Este projeto foi desenvolvido com o auxílio de **inteligência artificial** (Claude, da Anthropic), usada como **tutora técnica** durante o aprendizado de C# e .NET.

**Como a IA foi usada:**

- Explicar conceitos (injeção de dependência, Entity Framework Core, RabbitMQ, testes com mocks), comparando-os com TypeScript e NestJS, que eu já conhecia.
- Propor a estrutura do projeto e exemplos de código, que eu digitei, executei e adaptei.
- Apoiar a investigação de erros: incompatibilidade de versões de pacotes, conflito de portas entre um PostgreSQL local e o container, credenciais do RabbitMQ e um namespace com letra minúscula que impedia a compilação.
- Revisar os testes que escrevi e revisar esta documentação.

**O que foi feito por mim:**

- Configuração do ambiente, execução de cada etapa e diagnóstico dos erros com os comandos de terminal.
- Testes manuais da API (Postman) e do RabbitMQ (painel de gerenciamento).
- Escrita e correção de testes unitários.
- Decisões sobre o domínio do projeto (ordens de investimento) e versionamento com Git (branches por funcionalidade e pull requests).

Uso a IA como ferramenta para acelerar o aprendizado e o desenvolvimento, sempre procurando entender o porquê de cada decisão, e não apenas copiar o resultado.

---

## Licença

Este projeto está sob a licença **MIT**. Veja o arquivo [LICENSE](LICENSE) para mais detalhes.

---

## Autor

**Samir Dourado** - Desenvolvedor Full Stack

[![GitHub](https://img.shields.io/badge/GitHub-samirdourado-181717?logo=github)](https://github.com/samirdourado)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-samirdourado-0A66C2?logo=linkedin)](https://www.linkedin.com/in/samirdourado)