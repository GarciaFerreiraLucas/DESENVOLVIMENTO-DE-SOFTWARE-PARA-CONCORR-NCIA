# Trabalho N3 — Restaurante Concorrente (C# / .NET 10)

- **Aluno:** Lucas Garcia Ferreira
- **Disciplina:** Desenvolvimento de Software para Concorrência (7º Período — UniRV)
- **Problema escolhido:** **Restaurante Concorrente** (Produtor-Consumidor com buffer limitado e disputa de recursos compartilhados: Balcão de Pedidos, Fornos, Utensílios `Tábua`/`Faca`, Estoque e Caixa)
- **Tecnologia:** C# com **.NET 10** (aplicação console)

---

## 1. Descrição do Cenário

Um restaurante em horário de movimento possui vários participantes executando simultaneamente em suas próprias `Task`s, com intervalos aleatórios gerados por `Random.Shared`:

- **Garçons (`Garcom-1` a `Garcom-3`) — Produtores:** atendem mesas em tempos aleatórios, escolhem pratos do cardápio (`Hambúrguer Artesanal`, `Pizza Margherita`, `Lasanha Bolonhesa`, `Salada Caesar`) e depositam as comandas no **Balcão de Pedidos** (buffer de capacidade limitada).
- **Cozinheiros (`Cozinheiro-1` a `Cozinheiro-4`) — Consumidores:** retiram pedidos do **Balcão**, reservam ingredientes no **Estoque**, disputam os **Utensílios da Cozinha (`Tábua` e `Faca`)**, utilizam os **Fornos** (limite de 2 pratos assando simultaneamente para Pizza e Lasanha) e registram a venda no **Caixa**.
- **Registro de Log (`Logging/EventLogger.cs`):** cada evento é registrado com horário em milissegundos (`HH:mm:ss.fff`), ID da thread (`[Txx]`) e autor.

---

## 2. Como Executar e Opções do Menu

Pré-requisito: **.NET SDK 10.0** instalado.

```bash
# Abre o menu interativo no console
dotnet run

# Ou executa diretamente uma opção específica via linha de comando
dotnet run -- 1   # Solução Ingênua 1 (Race Condition / Estoque Negativo / Lost Update)
dotnet run -- 2   # Solução Ingênua 2 (Deadlock nos Utensílios)
dotnet run -- 3   # Solução Ingênua 3 (Espera Ocupada / Busy-Waiting)
dotnet run -- 4   # Solução Ideal (BlockingCollection + SemaphoreSlim + Lock Ordenado + ConcurrentDictionary)
dotnet run -- 5   # Comparação de Desempenho (Ingênua 3 vs. Ideal 1 Coz. vs. Ideal 4 Coz.)
```

### O que cada opção do menu faz

| Opção | Descrição | O que demonstra |
| :---: | :--- | :--- |
| **`[1]`** | **Solução Ingênua 1** — Sem Controle de Concorrência | Executa sem nenhuma sincronização em `Balcão`, `Estoque` e `Caixa`, provocando **Race Condition**, pedidos duplicados/perdidos, estouro de capacidade, exceção na `List<T>`, **estoque negativo** e **Lost Update**. |
| **`[2]`** | **Solução Ingênua 2** — Locks em Ordem Invertida nos Utensílios | Protege `Balcão`, `Estoque` e `Caixa` com `lock`, mas trava `Tábua` e `Faca` em ordens opostas conforme o prato, provocando **Deadlock (Espera Circular)** e bloqueios em cascata. |
| **`[3]`** | **Solução Ingênua 3** — Polling Contínuo no Balcão | Corrige o deadlock usando ordem global fixa (`Tábua -> Faca`), mas faz garçons e cozinheiros consultarem o balcão em laço `while` contínuo sem bloquear, provocando **Espera Ocupada (*Busy-Waiting*)**. |
| **`[4]`** | **Solução Ideal** — Concorrência Segura e Término Automático | Aplica `BlockingCollection<Pedido>`, `SemaphoreSlim(2)`, `ConcurrentDictionary` com reserva atômica e `lock` em ordem fixa. Encerra sozinha sem `Ctrl+C` e passa nas **3 verificações `[OK]`**. |
| **`[5]`** | **Comparação de Desempenho** | Executa a mesma carga (18 pedidos, balcão 4, estoque 30 un./item) em 3 modos (**Ingênua 3**, **Ideal com 1 cozinheiro** e **Ideal com 4 cozinheiros**) e exibe tabela comparativa de relógio, CPU, spins e speedup. |
| **`[0]`** | **Sair** | Encerra o programa com segurança. |

---

## 3. Soluções Ingênuas — Problemas, Causas e Prints

### 3.1 Solução Ingênua 1 — Sem Controle de Concorrência (`Solutions/SolucaoIngenua1.cs`)

- **Problemas provocados:** **Race Condition** no balcão (pedidos duplicados, pedidos perdidos, estouro da capacidade máxima e `ArgumentOutOfRangeException` na `List<Pedido>`), **Estoque Negativo** (*check-then-act*) e **Lost Update** no Caixa.
- **Por que acontece:** vários garçons e cozinheiros leem e modificam simultaneamente a mesma `List<Pedido>`, o mesmo estoque e o mesmo acumulador decimal do Caixa sem exclusão mútua. Entre o passo de leitura/verificação (*check*) e o passo de gravação (*act*), outra thread altera o estado compartilhado — fazendo dois cozinheiros pegarem a mesma comanda, consumirem o último ingrediente ao mesmo tempo (gerando saldo `-1`) e sobrescreverem o faturamento total um do outro.
- **Resultado no relatório:** falha nas verificações **1** e **2** (`[ERRO]`), com diferença real perdida no caixa (`R$ 154,00` na execução capturada) e saldos negativos (`Alface=-1, Queijo=-1, Tomate=-1`).

![Print da Solução Ingênua 1](docs/prints/ingenua1.png)

---

### 3.2 Solução Ingênua 2 — Locks em Ordem Invertida nos Utensílios (`Solutions/SolucaoIngenua2.cs`)

- **Problema provocado:** **Deadlock (Espera Circular)** nos utensílios da cozinha (`Tábua` e `Faca`) e bloqueio em cascata dos demais cozinheiros.
- **Por que acontece:** `Balcão`, `Estoque` e `Caixa` passam a ser protegidos por `lock` (eliminando as race conditions da Ingênua 1), porém os utensílios são adquiridos em **ordens opostas** conforme o prato:
  - `Hambúrguer Artesanal` / `Salada Caesar`: adquire **`Tábua` -> `Faca`**.
  - `Pizza Margherita` / `Lasanha Bolonhesa`: adquire **`Faca` -> `Tábua`**.
  Quando um cozinheiro segura `Tábua` esperando `Faca` enquanto outro segura `Faca` esperando `Tábua`, todas as **4 condições de Coffman** (exclusão mútua, posse e espera, não preempção e espera circular) se completam e a cozinha trava. Foi utilizado `Monitor.TryEnter` com timeout de segurança de `2500 ms` apenas para detectar o impasse e devolver o controle ao relatório sem travar o console indefinidamente.
- **Resultado no relatório:** falha nas verificações **1** (pedidos travados/não atendidos) e **3** (deadlock circular + bloqueios em cascata) com `[ERRO]`.

![Print da Solução Ingênua 2](docs/prints/ingenua2.png)

---

### 3.3 Solução Ingênua 3 — Polling Contínuo no Balcão (`Solutions/SolucaoIngenua3.cs`)

- **Problema provocado:** **Espera Ocupada (*Busy-Waiting* / *Spin-Wait*)**, consumindo CPU desnecessariamente em milhões de iterações vazias.
- **Por que acontece:** a ordem dos locks nos utensílios é corrigida para a ordem global fixa (`Tábua -> Faca`), eliminando o deadlock. Contudo, quando o balcão está cheio (para garçons) ou vazio (para cozinheiros), as threads permanecem girando em um laço `while` contínuo testando o `lock` do balcão repetidamente sem suspender nem aguardar sinalização. Os dados finais ficam corretos, mas o processo queima CPU com mais de **10 milhões de verificações inúteis** em menos de 1,3 segundo.
- **Resultado no relatório:** passa nas verificações **1** e **2**, mas falha na verificação **3** (`[ERRO]`) pela espera ocupada.

![Print da Solução Ingênua 3](docs/prints/ingenua3.png)

---

## 4. Solução Ideal (`Solutions/SolucaoIdeal.cs`)

### Ferramentas utilizadas

| Recurso | Ferramenta em C# / .NET | Papel na Solução Ideal |
| :--- | :--- | :--- |
| **Balcão de Pedidos (Produtor-Consumidor)** | `BlockingCollection<Pedido>(boundedCapacity: 4)` + `CompleteAdding()` + `GetConsumingEnumerable()` | Garante capacidade limitada, bloqueio eficiente sem *busy-waiting* e encerramento automático limpo sem `Ctrl+C`. |
| **Fornos da Cozinha** | `SemaphoreSlim(2, 2)` | Limita a no máximo 2 pratos assando simultaneamente (`Pizza Margherita` e `Lasanha Bolonhesa`), com liberação garantida em `finally`. |
| **Utensílios (`Tábua` e `Faca`)** | `lock` com **Hierarquia de Recursos (Ordem Global Fixa: `Tábua -> Faca`)** | Garante exclusão mútua quebrando a condição de espera circular de Coffman. |
| **Estoque de Ingredientes** | `ConcurrentDictionary<string, int>` + `lock` atômico | Reserva todos os ingredientes do prato em uma única operação atômica; recusa o pedido se faltar algum item, impedindo saldo negativo. |
| **Caixa** | `lock` (faturamento) + `ConcurrentDictionary.AddOrUpdate` (vendas por prato) | Garante faturamento 100% exato sem *Lost Update* e contagem thread-safe de vendas por prato. |

### Por que resolve o problema

1. **Bloqueio cooperativo sem espera ocupada:** ao contrário do `while` da Ingênua 3, `BlockingCollection<Pedido>` suspende a thread produtora quando o balcão atinge a capacidade máxima e suspende as threads consumidoras quando o balcão está vazio, acordando-as apenas quando o estado realmente muda (`0` spins).
2. **Término automático sem `Ctrl+C`:** assim que todas as `Task`s de garçons concluem (`await Task.WhenAll(tarefasGarcons)`), o coordenador chama `balcaoSeguro.CompleteAdding()`. Cada cozinheiro consome o restante via `foreach (var pedido in balcao.GetConsumingEnumerable())` e sai naturalmente quando o último prato é retirado.
3. **Integridade total e ausência de deadlock:** a ordenação global (`Tábua -> Faca`) elimina qualquer ciclo de espera, a reserva atômica impede estoque negativo mesmo sob disputa simultânea e o `lock` + `AddOrUpdate` protege o Caixa contra *Lost Updates*.

### O que acontece sem essas ferramentas

- **Sem `BlockingCollection`:** voltamos à **Race Condition** da Ingênua 1 (com `List<T>` desprotegida: duplicidade, perda e exceções) ou à **Espera Ocupada** da Ingênua 3 (com `lock` + `while`: milhões de spins queimando CPU).
- **Sem ordenação global nos `lock`s dos utensílios:** voltamos ao **Deadlock** da Ingênua 2 (espera circular travando a cozinha).
- **Sem operação atômica no `Estoque` (mesmo usando `ConcurrentDictionary`):** verificar e descontar em passos separados continua permitindo **estoque negativo** (*"coleção segura != lógica segura"*).
- **Sem `lock` no `Caixa`:** voltamos ao **Lost Update**, perdendo faturamento real entre leituras e escritas concorrentes.
- **Sem `SemaphoreSlim(2)` nos fornos:** todos os cozinheiros colocariam pratos simultaneamente sem respeitar o limite físico de 2 fornos.

### Print do relatório da Solução Ideal (todas as 3 verificações `[OK]`)

![Print da Solução Ideal](docs/prints/ideal.png)

---

## 5. As 3 Verificações Automáticas e Comparação de Desempenho

Ao final de toda simulação, `Models/RelatorioSimulacao.cs` executa automaticamente **3 verificações**, impressas como `[OK]` ou `[ERRO]`:

1. **Integridade dos pedidos:** valida que `PedidosCriados == PedidosUnicosFinalizados + PedidosRecusadosSemEstoque`, sem duplicidades, sem pedidos perdidos, sem pedidos travados, sem estouro de capacidade e sem exceções de concorrência.
2. **Consistência financeira e de estoque:** valida que `FaturamentoRegistradoCaixa == FaturamentoEsperado`, `VendasRegistradasCaixa == VendasEsperadas`, `LostUpdatesCaixa == 0` e nenhum ingrediente ficou negativo (`>= 0`).
3. **Eficiência e liveness:** valida que o programa encerrou sem deadlock circular (`0`), sem bloqueios em cascata (`0`) e sem espera ocupada (`IteracoesEsperaOcupada == 0`).

### Resultado real da Comparação de Desempenho (`dotnet run -- 5`)

Mesma carga em todas as execuções: **3 Garçons × 6 pedidos = 18 pedidos**, **Balcão capacidade 4**, **Estoque uniforme de 30 unidades por ingrediente**.

| Solução | Tempo de Relógio | Tempo de CPU | Uso Médio de CPU | Spins Desperdiçados | Status (3 Verificações) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Ingênua 3** (*Busy-Wait*, 4 cozinheiros) | `1,85 s` | `0,922 s` | `50%` | `5.197.071` | **`[ERRO]`** |
| **Ideal** (`BlockingCollection`, 1 cozinheiro) | `5,59 s` | `0,078 s` | `1%` | `0` | **`[OK]`** |
| **Ideal** (`BlockingCollection`, 4 cozinheiros) | `1,66 s` | `0,062 s` | `4%` | `0` | **`[OK]`** |

- **Economia de CPU (Ingênua 3 -> Ideal com 4 cozinheiros):** **93,2% menos tempo de CPU** (`0,922 s -> 0,062 s`) e **5.197.071 spins eliminados**.
- **Ganho de paralelismo (Ideal 1 cozinheiro -> 4 cozinheiros):** **3,36x mais rápido** (`5,59 s -> 1,66 s`) mantendo todas as 3 verificações **`[OK]`**.

![Print da Comparação de Desempenho](docs/prints/comparacao.png)

---

## 6. Estrutura do Projeto

```text
.
├── Program.cs                        # Menu interativo no console (opções 1 a 5 e suporte CLI)
├── RestauranteConcorrente.csproj     # Projeto .NET 10
├── docs/
│   └── prints/                       # Prints reais das execuções (Ingênuas 1-3, Ideal e Comparação)
├── Logging/
│   └── EventLogger.cs                # Logger com horário (ms), thread, autor e modo silencioso
├── Models/
│   ├── Prato.cs                      # Modelo de prato (nome, preço, ingredientes, tempos)
│   ├── Cardapio.cs                   # Cardápio com seleção aleatória (Random.Shared)
│   ├── Pedido.cs                     # Comanda do pedido e status
│   ├── Resultados.cs                 # Contadores locais retornados por cada Task
│   └── RelatorioSimulacao.cs         # Relatório final com contadores e 3 verificações [OK]/[ERRO]
├── Participants/
│   ├── Garcom.cs                     # Participante produtor (Task)
│   └── Cozinheiro.cs                 # Participante consumidor (Task)
├── Resources/
│   ├── BalcaoPedidos.cs              # Balcão (sem controle e com lock)
│   ├── Estoque.cs                    # Estoque com ConcurrentDictionary (sem controle e atômico)
│   ├── Caixa.cs                      # Caixa (sem controle e lock + AddOrUpdate)
│   └── UtensiliosCozinha.cs          # Tábua e Faca (ordem invertida vs. ordem global fixa)
└── Solutions/
    ├── ISolucaoSimulacao.cs          # Interface comum das soluções
    ├── SolucaoIngenua1.cs            # Ingênua 1: Race Condition / Lost Update / Estoque Negativo
    ├── SolucaoIngenua2.cs            # Ingênua 2: Deadlock nos Utensílios
    ├── SolucaoIngenua3.cs            # Ingênua 3: Espera Ocupada (Busy-Waiting)
    ├── SolucaoIdeal.cs               # Solução Ideal: BlockingCollection + SemaphoreSlim + Lock Ordenado
    └── ComparadorDesempenho.cs       # Benchmark comparando Ingênua 3 x Ideal (1 e 4 cozinheiros)
```

---

## 7. Ferramentas de IA Utilizadas

- **Antigravity / Gemini:** utilizado como apoio na estruturação das classes em C# (.NET 10), implementação da `SolucaoIdeal` (`BlockingCollection`, `SemaphoreSlim`, `ConcurrentDictionary` e `lock` ordenado), criação do `ComparadorDesempenho`, validação das 3 verificações automáticas `[OK]`/`[ERRO]` e revisão técnica da documentação no `README.md`.
