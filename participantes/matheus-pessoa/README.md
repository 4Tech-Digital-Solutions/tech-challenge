# Entrega — matheus-pessoa

## 1. Resumo da entrega

Corrigi os defeitos do módulo de Beneficiários e implementei o que faltava na API: consulta
por id, atualização, exclusão lógica, paginação e filtros combináveis. A regra saiu do
controller e foi para `BeneficiarioServico` (aplicação) e `Beneficiario` /
`ValidacaoDeBeneficiario` (domínio), no mesmo padrão do módulo de Planos. A unicidade do CPF
passou a ser garantida por índice único no banco (`IX_Beneficiarios_Cpf`), e não pela
consulta prévia. Escrevi testes de integração para cadastro, listagem, regressões e
quantidade de consultas por página. A suíte tem 50 testes, todos verdes.

No frontend terminei a parte de Beneficiários seguindo o padrão do bloco de Planos:
listagem com nome do plano, filtros combináveis, paginação, cadastro e edição com validação
no cliente, e erros 400/409/422 exibidos na tela.

Dois testes da suíte pública foram alterados porque contradiziam a SPEC (detalhes em 2.3).

---

## 2. Decisões

### 2.1 Defeitos que encontrei no código base

**1. Unicidade de CPF sem garantia no banco**

- **Onde:** `Controllers/BeneficiariosController.cs` (original) e `Infraestrutura/AppDbContext.cs`
- **O que estava errado:** o comentário dizia que "a garantia de unicidade é o índice único
  da tabela", mas o índice não existia; Planos tinha `HasIndex(...).IsUnique()`,
  Beneficiários não. A única proteção era `_db.Beneficiarios.Any(...)` antes do `Add`.
- **Como percebi:** leitura do código comparando com `PlanoServico` e o `AppDbContext`.
- **Como corrigi:** `HasIndex(b => b.Cpf).IsUnique()` + migration `CpfUnico`. Em
  `BeneficiarioServico.CriarAsync`, a violação `23505` em `IX_Beneficiarios_Cpf` vira `409`.
- **O que quebraria em produção:** dois cadastros simultâneos do mesmo CPF (duplo clique,
  retry de integração) passam os dois pela consulta e gravam duas linhas.

**2. Chamada bloqueante dentro de método `async`**

- **Onde:** `BeneficiariosController.Criar` (original), `_db.Beneficiarios.Any(...)`
- **O que estava errado:** `Any` síncrono dentro de `async Task`, contra a SPEC 7.
- **Como corrigi:** toda consulta usa `AnyAsync` / `FirstOrDefaultAsync` /
  `CountAsync` / `ToListAsync` com `CancellationToken`.
- **O que quebraria em produção:** sob carga, bloqueia threads do pool e degrada a API inteira.

**3. Over-posting: POST recebia a entidade de domínio**

- **Onde:** `Criar([FromBody] Beneficiario beneficiario)`
- **O que estava errado:** o cliente podia definir `id`, `status`, `data_cadastro` e até a
  navegação `plano`.
- **Como corrigi:** `BeneficiarioCriarRequest` só com `nome_completo`, `cpf`,
  `data_nascimento` e `plano_id`; `Id`, `Status = ATIVO` e `DataCadastro = UtcNow` são
  definidos em `BeneficiarioServico.CriarAsync`.
- **O que quebraria em produção:** cadastro já nascendo `INATIVO`, com data retroativa ou
  com id escolhido pelo cliente.

**4. Validação de CPF só por tamanho**

- **Onde:** `if (beneficiario.Cpf.Length == 11)`
- **O que estava errado:** aceitava letras, dígitos verificadores errados e `11111111111`;
  e um `cpf` ausente dava `NullReferenceException` (500).
- **Como corrigi:** `ValidacaoDeBeneficiario.CpfValido`: só dígitos, rejeita sequência
  repetida, confere os dois verificadores.

**5. Códigos de resposta e corpo de erro fora do contrato**

- **O que estava errado:** CPF duplicado respondia `400` (SPEC: `409`); sucesso respondia
  `200` sem `Location` (SPEC: `201`); erros eram strings soltas, não o `ErroResponse` usado
  em Planos. Plano inexistente estourava a FK e virava `500` (SPEC: `422`); plano excluído
  era aceito.
- **Como corrigi:** exceções de domínio (`ValidacaoException`, `ConflitoException`,
  `NaoProcessavelException`, `NaoEncontradoException`) tratadas pelo middleware existente;
  `CreatedAtAction` no POST.

**6. Listagem com N+1 e sem envelope**

- **Onde:** `Listar()` original
- **O que estava errado:** o comentário dizia que `FindAsync` usava o cache e fazia uma
  única ida ao banco, mas o cache só tem o que já foi rastreado: cada plano distinto gerava
  uma consulta. Além disso a lista vinha inteira, sem paginação nem envelope, e plano
  excluído vinha `null` por causa do query filter.
- **Como percebi:** teste de quantidade de consultas (`ContadorDeConsultas`) e leitura.
- **Como corrigi:** `BeneficiarioServico.ListarAsync` faz um `CountAsync` e uma consulta
  com `join` em Planos (ignorando o filtro de exclusão, para preservar o nome de plano
  excluído). São no máximo duas consultas, qualquer que seja o tamanho da página.

**7. Defeito meu, encontrado na validação final: excluído aparecia na listagem**

- **Onde:** `Aplicacao/BeneficiarioServico.cs`, `ListarAsync`
- **O que estava errado:** o `join` com `db.Planos.IgnoreQueryFilters()` (para mostrar o
  nome de plano excluído) desligava também o filtro de exclusão de Beneficiário: no EF Core
  o `IgnoreQueryFilters()` vale para todas as entidades da consulta. O `total` vinha certo,
  porque o `CountAsync` não tem o join, mas o beneficiário excluído aparecia em `dados`.
- **Como percebi:** subindo a imagem publicada e exercitando a API fora da suíte
  (excluir e listar). Nem a suíte nem o `verificar.sh` pegavam: os dois olhavam o `total`.
- **Como corrigi:** `Where(b => b.ExcluidoEm == null)` explícito na consulta base, e o teste
  `Listar_nao_devolve_beneficiario_excluido_nos_dados`, que falha sem a correção.
- **O que quebraria em produção:** a tela mostraria um beneficiário apagado, e a contagem
  não bateria com a quantidade de linhas.

### 2.2 Pontos em que a especificação não definiu o comportamento

**1. Ordenação da listagem**

- **O que decidi:** `data_cadastro` ascendente, desempate por `id`.
- **Por quê:** `data_cadastro` sozinha pode empatar; o `id` torna a ordem total, que é o
  que garante paginação estável (cada registro exatamente uma vez).

**2. PUT exige todos os campos**

- **O que decidi:** `nome_completo`, `data_nascimento`, `plano_id` e `status` são
  obrigatórios no PUT (substituição completa); faltando algum, `400`.
- **Por quê:** é a semântica de PUT, e evita ambiguidade entre "não enviado" e "apagar".

**3. Inativo: o que conta como "alteração"**

- **O que decidi:** em `Beneficiario.Atualizar`, se o registro está `INATIVO` e nome, data
  ou plano diferem do atual, responde `409`. Reenviar os mesmos dados mudando só o
  `status` é permitido (reativação).
- **Por quê:** a SPEC congela os dados mas permite reativar, e o PUT carrega o recurso
  inteiro.

**4. Plano excluído em atualização de beneficiário já vinculado**

- **O que a spec não define:** a seção 4.2 diz que plano excluído "não pode ser
  referenciado por atualizações" e, na mesma seção, que quem já estava nele "continua válido
  e permanece vinculado". Não diz o que acontece num PUT de quem já está nesse plano.
- **O que decidi:** em `BeneficiarioServico.AtualizarAsync`, a existência do plano só é
  conferida quando o `plano_id` muda. Quem já estava no plano excluído continua editável
  (nome, data, status) sem trocar de plano; trocar *para* um plano excluído responde `422`.
- **Por quê:** a leitura literal (validar sempre) travaria o beneficiário: nem reativar ele
  conseguiria sem trocar de plano, contradizendo o "permanece vinculado". Manter o mesmo
  `plano_id` não é uma nova referência, é a que já existia.
- **O que eu consideraria se fosse decidir diferente:** validar sempre e exigir migração de
  plano. Faria sentido se a regra de negócio fosse "plano excluído não pode ter alteração
  nenhuma", mas aí eu confirmaria com o time antes, por ser mais restritivo.
- **Testes:** `Plano_excluido_preserva_nome_na_listagem_mas_rejeita_novo_vinculo` (mantendo
  o plano: `200`) e `Trocar_para_plano_excluido_retorna_422`.

**5. Nome do plano na listagem**

- **O que decidi:** a resposta inclui `plano_nome` (campo extra, aditivo).
- **Por quê:** a interface precisa mostrar o nome mesmo de plano excluído, que não vem em
  `GET /planos`.

**6. Status numérico**

- **O que decidi:** `JsonStringEnumConverter(allowIntegerValues: false)`; `"status": 1`
  responde `400`.
- **Por quê:** o contrato define `ATIVO | INATIVO` em texto; aceitar `1` seria contrato
  implícito.

**7. Página além do total**

- **O que decidi:** quando o deslocamento passa do total, responde só com a contagem, sem
  executar a consulta de dados.

### 2.3 Inconsistências que percebi

**1. Tamanho padrão da página**

- **A spec diz:** quando ausente, `tamanho` é 10 (seção 3).
- **O teste esperava:** 20 (`Listar_sem_informar_tamanho_deve_devolver_20_itens_por_pagina`).
- **Segui:** a SPEC. O teste foi renomeado para `..._10_itens_por_pagina` e ajustado.
- **Por quê:** a SPEC é o contrato com o cliente; o teste estava errado.

**2. Atualização de beneficiário inativo**

- **A spec diz:** inativo é registro congelado; alteração cadastral responde `409` (2.3).
- **O teste esperava:** `200` com o nome alterado
  (`Atualizar_dados_de_beneficiario_inativo_deve_devolver_200`).
- **Segui:** a SPEC. O teste virou `..._deve_devolver_409` e agora também confere, por
  `GET`, que o nome não foi gravado.

**3. Comentários do código base que não batiam com o código**

- O comentário sobre "índice único" e o sobre "uma única ida ao banco" descreviam
  garantias que não existiam (defeitos 1 e 6).

### 2.4 Decisões técnicas

- **SDK fixado** em `global.json` (10.0.404) e no Dockerfile (`sdk:10.0.404`,
  `aspnet:10.0.15`): build local e imagem publicada usam a mesma versão.
- **Exclusão lógica** de Beneficiário com `HasQueryFilter(ExcluidoEm == null)`, igual a
  Planos. O índice de CPF não é filtrado, então o CPF de excluído continua ocupado.
- **Checagem prévia de CPF mantida** em `CriarAsync` só para responder rápido no caso
  comum; a garantia é o índice.
- **Log de requisição estruturado** em `Program.cs` (`{Metodo} {Rota} {StatusCode}
  {DuracaoMs}`), sem interpolação.
- **`ContadorDeConsultas`** (interceptor do EF registrado no `ApiFixture`) para testar que
  a listagem não cresce em consultas com o tamanho da página.
- **SSH.NET 2026.0.0 fixado nos testes:** o Testcontainers traz a 2025.1.0 como dependência
  transitiva, com duas vulnerabilidades de severidade alta (GHSA-mggc-4xg6-vcxf,
  GHSA-q939-rpr3-3284).
- **Frontend:** `takeUntilDestroyed(this.destroyRef)` em Planos, para poder recarregar fora
  do construtor.

### 2.5 O que ficou de fora

Dentro do escopo pedido, nada. Além dos 50 testes da suíte e do `verificar.sh` (37/37),
validei a imagem publicada com 69 casos de borda da SPEC (over-posting, limites de
nome/CPF/data, congelamento de inativo, plano excluído, paginação percorrida página a
página, filtros combinados, contrato de erro e 20 POSTs simultâneos com o mesmo CPF).

Não fiz pipeline de CI/CD nem deploy: não foi pedido, e o README do desafio diz que escopo
extra não pontua. Num cenário real, eu começaria por uma esteira que roda `dotnet test` e o
build do Angular a cada PR e publica as imagens multi-arquitetura ao criar uma tag.

---

## 3. Uso de IA

**Nível de uso:** intenso

### 3.1 Ferramentas

- **Codex:** implementação, depuração e testes do backend e do frontend; Dockerfiles e
  subida dos containers.
- **Claude Code:** revisão final, implementação da regra de plano excluído no PUT (decisão
  minha, ver 2.2), organização dos commits, publicação das imagens, execução do
  `verificar.sh` e rascunho deste README a partir do código.
  Também usei para analisar e rastrear o código e depurar algumas funcionalidades.

### 3.2 Os 3 prompts que mais influenciaram o resultado

Não guardei o histórico completo das conversas. Os prompts abaixo foram reconstruídos de
memória, mantendo o sentido do que pedi.

**Prompt 1: análise inicial do back-end**

> "Pense como um analista sênior. Valide o projeto usando como referência projetos que já
> criei e projetos grandes do GitHub que sigam o padrão de grandes empresas que usam .NET.
> Crie um arquivo com o estudo do back-end avaliando performance, segurança, integridade
> dos dados, validações e tratamento de erros. Analise as solicitações do desafio e vamos
> fazer a validação juntos."

- Aceitei: o estudo apontou os problemas que viraram a lista da seção 2.1. Validei cada
  um no código antes de corrigir.
- Descartei: a primeira sugestão para o CPF duplicado era só uma validação no código.
  Num sistema que várias pessoas usam ao mesmo tempo, isso não basta, porque duas
  requisições simultâneas passam pela validação juntas. Pedi para garantir também no
  banco de dados, e o `DbContext` passou a ter o CPF como único (índice único), com a
  validação no código mantida para devolver uma mensagem clara.

**Prompt 2: Docker e testes**

> "Analise e rode o Docker, configurando para rodar local. Faça testes unitários e
> execute os testes a cada modificação."

- Aceitei: os Dockerfiles e o compose para subir a aplicação local, e o ciclo de rodar a
  suíte de testes depois de cada mudança.
- Ajustei: o desafio define critérios para o Docker, e adicionei conforme a documentação:
  o compose da entrega usa `image:` (não `build:`), as imagens são públicas e
  `linux/amd64`, a API responde na porta 9999 e o PostgreSQL só é considerado pronto
  pelo healthcheck.

**Prompt 3: testes e revisão de cada correção**

> "Para cada correção, crie testes unitários de validação e de integração. Depois analise
> comigo como a ação foi implementada, inclusive no front-end."

- Aceitei: cada correção entrou acompanhada de teste (os 50 testes do back-end, com
  PostgreSQL real via Testcontainers) e dos testes de componente do front-end. Revisei
  como cada ação foi criada e pesquisei critérios de validação para o formulário.
- Ajustei: conferi os testes contra a SPEC; onde o teste existente contradizia a SPEC,
  segui a SPEC e registrei o motivo na seção 2.3.

### 3.3 O que fiz sem IA

Meu jeito de trabalhar foi: identificar o problema, descrever a ideia e o que precisava ser
feito, deixar a IA gerar o código e depois revisar o resultado e procurar melhorias.

O que identifiquei por análise própria:

- **Várias consultas ao banco na listagem.** O `Listar` original fazia uma ida ao
  `DbContext` por beneficiário (`FindAsync` dentro do `foreach`), e a quantidade de
  consultas crescia com a página. Analisei as expressões lambda das consultas do EF para
  chegar a uma consulta só para os dados, mais uma para a contagem.
- **CPF sem unicidade no banco.** Identifiquei que, com várias requisições simultâneas, a
  consulta prévia não segura a duplicidade. A ideia foi definir o CPF como único no
  `DbContext` (índice único) e manter a validação antes de gravar, tratando o erro de
  integridade do banco para que ele vire `409` em vez de derrubar a requisição com `500`.
- **Validação e busca no frontend.** Analisei os critérios de validação do formulário e o
  comportamento da busca com filtros na tela.
- **Decisões diante da SPEC:** seguir a SPEC onde ela divergia dos testes (2.3) e a regra
  do plano excluído no PUT (2.2, item 4).

Onde dependi mais de IA: Docker. Usei IA em grande parte para gerar os Dockerfiles e o
compose e subir a aplicação como o desafio pede. O conceito eu conheço: numa EC2 ou
máquina Linux, o que importa é deixar Dockerfile e compose prontos para a aplicação subir
com um `docker compose up`, sem passo manual.

### 3.4 O que ainda não domino

- **Testcontainers:** entendo como funciona (um PostgreSQL descartável em container por
  execução da suíte, com a API apontando para ele pelo `ApiFixture`), mas usei bastante a
  IA para configurar e estruturar a fixture e montar a massa de dados dos testes.
- **Docker:** como descrevi em 3.3, os Dockerfiles e o compose foram gerados em grande parte
  com IA.
- **Testes de front-end:** os testes de componente do Angular são algo que tenho
  estudado. Ainda não domino bem, mas consigo utilizar e entender o que cada um verifica.

---

## 4. Perguntas de compreensão

### 4.1 Concorrência

Em duas camadas. A primeira, em `BeneficiarioServico.CriarAsync`, é uma consulta
`IgnoreQueryFilters().AnyAsync(b => b.Cpf == dados.Cpf)`: ela ignora o filtro de exclusão
lógica, então pega até CPF de beneficiário excluído, e responde `409` no caso comum. Essa
consulta não garante nada sob concorrência: duas requisições simultâneas podem consultar ao
mesmo tempo, as duas recebem "não existe" e as duas seguem para o `SaveChangesAsync`.

A garantia está no banco: o índice único `IX_Beneficiarios_Cpf`, criado pela migration
`20261204164317_CpfUnico` a partir de `HasIndex(b => b.Cpf).IsUnique()` no `AppDbContext`.
O PostgreSQL serializa as duas inserções no índice: a primeira grava e a segunda falha com
`unique_violation` (SQLSTATE `23505`). O `catch (DbUpdateException e) when (e.InnerException
is PostgresException { SqlState: "23505", ConstraintName: "IX_Beneficiarios_Cpf" })`
traduz essa falha em `ConflitoException`, que o middleware devolve como `409`. O filtro por
`ConstraintName` evita confundir com outra violação de unicidade. Como o índice não tem
filtro por `ExcluidoEm`, o CPF de um excluído continua ocupado. Há teste disparando
criações simultâneas com o mesmo CPF e conferindo que só uma retorna `201`.

### 4.2 Um defeito que você corrigiu

O `Criar` original confiava só em `_db.Beneficiarios.Any(b => b.Cpf == beneficiario.Cpf)`
antes do `Add`, e o comentário dizia que a garantia era o índice único da tabela. Só que o
índice não existia: o `AppDbContext` declarava `IsUnique()` para `Nome` e `CodigoRegistroAns`
de Plano, mas nada para `Cpf` de Beneficiário. Ou seja, a proteção real era um "consulta e
depois insere", que tem janela de corrida entre as duas operações.

Em produção isso quebra sem fazer barulho: um usuário dá duplo clique em "Salvar", ou uma
integração faz retry por timeout enquanto a primeira requisição ainda está gravando. As duas
passam pelo `Any`, as duas inserem, e o sistema passa a ter dois beneficiários com o mesmo
CPF, o que é grave numa operadora de saúde (cobrança e carteirinha duplicadas, auditoria
ANS). Depois disso nem dá para criar o índice sem limpar os dados antes. Ainda por cima o
`Any` era síncrono dentro de método `async`, bloqueando thread. A correção foi criar o
índice (migration `CpfUnico`), traduzir o `23505` em `409` e trocar para `AnyAsync`.

### 4.3 O trecho mais complexo

Escolhi o `BeneficiarioServico.ListarAsync`, a listagem com filtros e paginação.

No código original, dentro do `foreach`, ele fazia uma requisição no banco de dados para
cada beneficiário (`FindAsync` do plano). Ou seja, várias consultas SQL, e quanto maior a
página, mais consultas.

O que foi modificado: usei as funcionalidades do Entity Framework, com consultas em
expressões lambda e um *left join* com a tabela de planos (`DefaultIfEmpty`), trazendo o
nome do plano junto na mesma consulta. Agora são sempre duas consultas, uma para contar o
total e outra para buscar os dados da página, independente do tamanho da página.

Ordeno por data de cadastro e depois por `Id` antes de paginar para a listagem ficar
estável: se dois beneficiários têm a mesma data, o `Id` desempata e a ordem é sempre a
mesma, então nenhum registro se repete ou some entre uma página e outra.

Também filtro os excluídos de forma explícita (`ExcluidoEm == null`), porque o join usa
`IgnoreQueryFilters()` para mostrar o nome de plano excluído, e isso desliga o filtro de
exclusão de todas as entidades da consulta. Esse foi o defeito nº 7 da seção 2.1.
