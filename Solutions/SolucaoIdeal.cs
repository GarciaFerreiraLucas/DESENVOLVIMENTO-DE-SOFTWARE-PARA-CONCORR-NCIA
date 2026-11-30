using System.Collections.Concurrent;
using System.Diagnostics;
using RestauranteConcorrente.Logging;
using RestauranteConcorrente.Models;
using RestauranteConcorrente.Resources;

namespace RestauranteConcorrente.Solutions;

/// <summary>
/// SOLUÇÃO IDEAL — CONCORRÊNCIA SEGURA, EFICIENTE E COM TÉRMINO AUTOMÁTICO.
/// Combina as ferramentas adequadas do .NET para cada recurso compartilhado:
/// - Balcão (Produtor-Consumidor): BlockingCollection&lt;Pedido&gt; com capacidade limitada,
///   CompleteAdding() e GetConsumingEnumerable() (zero race condition, zero espera ocupada
///   e encerramento automático sem Ctrl+C).
/// - Fornos: SemaphoreSlim(2, 2) limitando pratos assados simultaneamente (Pizza/Lasanha).
/// - Utensílios (Tábua e Faca): lock em ordem global fixa (Tábua -&gt; Faca), eliminando deadlock.
/// - Estoque: ConcurrentDictionary&lt;string, int&gt; com reserva atômica via lock (nunca negativo).
/// - Caixa: lock no faturamento + ConcurrentDictionary.AddOrUpdate nas vendas por prato.
/// </summary>
public sealed class SolucaoIdeal : ISolucaoSimulacao
{
    private readonly int _quantidadeGarcons;
    private readonly int _pedidosPorGarcom;
    private readonly int _quantidadeCozinheiros;
    private readonly int _capacidadeBalcao;
    private readonly int _quantidadeFornos;
    private readonly int? _saldoEstoqueUniforme;
    private readonly bool _silencioso;

    public int Numero => 4;
    public string Titulo => "Solução Ideal — BlockingCollection, SemaphoreSlim, ConcurrentDictionary e Lock Ordenado";
    public string ProblemaDemonstrado => "Nenhum — Solução correta (todas as 3 verificações [OK] e término automático)";

    private readonly EventLogger _logger;

    public SolucaoIdeal(
        int quantidadeGarcons = 3,
        int pedidosPorGarcom = 6,
        int quantidadeCozinheiros = 4,
        int capacidadeBalcao = 4,
        int quantidadeFornos = 2,
        int? saldoEstoqueUniforme = null,
        bool silencioso = false)
    {
        _quantidadeGarcons = quantidadeGarcons;
        _pedidosPorGarcom = pedidosPorGarcom;
        _quantidadeCozinheiros = quantidadeCozinheiros;
        _capacidadeBalcao = capacidadeBalcao;
        _quantidadeFornos = quantidadeFornos;
        _saldoEstoqueUniforme = saldoEstoqueUniforme;
        _silencioso = silencioso;
        _logger = new EventLogger(silencioso);
    }

    public async Task<RelatorioSimulacao> ExecutarAsync()
    {
        var processo = Process.GetCurrentProcess();
        var cpuInicio = processo.TotalProcessorTime;
        var cronometro = Stopwatch.StartNew();

        _logger.Linha("================================================================================", ConsoleColor.Green);
        _logger.Linha("  RESTAURANTE CONCORRENTE — SOLUÇÃO IDEAL (CONCORRÊNCIA SEGURA E SEM BUSY-WAIT)", ConsoleColor.Green);
        _logger.Linha($"  Participantes: {_quantidadeGarcons} Garçons ({_pedidosPorGarcom} pedidos cada) + {_quantidadeCozinheiros} Cozinheiros | Balcão: {_capacidadeBalcao} | Fornos: {_quantidadeFornos}", ConsoleColor.Gray);
        _logger.Linha("  Ferramentas: BlockingCollection<Pedido> + SemaphoreSlim(2) + Lock Ordenado [Tábua -> Faca] + ConcurrentDictionary", ConsoleColor.DarkGreen);
        _logger.Linha("================================================================================", ConsoleColor.Green);

        using var balcaoSeguro = new BlockingCollection<Pedido>(boundedCapacity: _capacidadeBalcao);
        using var fornos = new SemaphoreSlim(_quantidadeFornos, _quantidadeFornos);
        var estoque = new Estoque(_logger, saldoUniforme: _saldoEstoqueUniforme);
        var caixa = new Caixa(_logger);
        var utensilios = new UtensiliosCozinha(_logger);
        int fornosOcupados = 0;

        // Tasks produtoras (Garçons): bloqueiam automaticamente sem gastar CPU se o balcão encher
        var tarefasGarcons = Enumerable.Range(1, _quantidadeGarcons)
            .Select(id => Task.Run(() => ExecutarGarcomSeguro(id, balcaoSeguro)))
            .ToArray();

        // Tasks consumidoras (Cozinheiros): dormem automaticamente quando o balcão está vazio
        // e encerram sozinhas após CompleteAdding() quando o último pedido é retirado
        var tarefasCozinheiros = Enumerable.Range(1, _quantidadeCozinheiros)
            .Select(id => Task.Run(() => ExecutarCozinheiroSeguro(
                id,
                balcaoSeguro,
                fornos,
                () => Interlocked.Increment(ref fornosOcupados),
                () => Interlocked.Decrement(ref fornosOcupados),
                estoque,
                caixa,
                utensilios)))
            .ToArray();

        // Aguarda todos os garçons terminarem e sinaliza o fim de novos pedidos (término automático)
        var resultadosGarcons = await Task.WhenAll(tarefasGarcons);
        balcaoSeguro.CompleteAdding();
        _logger.Registrar("Sistema", "Todos os garçons finalizaram (CompleteAdding). Aguardando a cozinha esvaziar o balcão...");

        var resultadosCozinheiros = await Task.WhenAll(tarefasCozinheiros);

        cronometro.Stop();
        var cpuConsumido = processo.TotalProcessorTime - cpuInicio;

        var relatorio = GerarRelatorio(
            resultadosGarcons,
            resultadosCozinheiros,
            estoque,
            caixa,
            cronometro.Elapsed,
            cpuConsumido);

        if (!_silencioso)
        {
            relatorio.Exibir(_logger);
        }

        return relatorio;
    }

    private ResultadoGarcom ExecutarGarcomSeguro(int id, BlockingCollection<Pedido> balcao)
    {
        string nome = $"Garcom-{id}";
        var resultado = new ResultadoGarcom { Autor = nome };
        _logger.Registrar(nome, "Iniciou expediente no salão.", TipoEvento.Garcom);

        for (int i = 1; i <= _pedidosPorGarcom; i++)
        {
            Thread.Sleep(Random.Shared.Next(45, 130));

            var prato = Cardapio.EscolherAleatorio();
            var pedido = new Pedido($"G{id}-{i:D2}", prato, nome);
            _logger.Registrar(nome, $"Anotou pedido {pedido}.", TipoEvento.Garcom);

            // BlockingCollection.Add bloqueia eficientemente se o balcão atingir a capacidade máxima
            pedido.Status = StatusPedido.NoBalcao;
            balcao.Add(pedido);
            resultado.PedidosCriados.Add(pedido);

            _logger.Registrar(
                nome,
                $"Colocou pedido {pedido} no balcão seguro ({balcao.Count}/{_capacidadeBalcao}).",
                TipoEvento.Garcom);
        }

        _logger.Registrar(
            nome,
            $"Encerrou expediente ({resultado.PedidosCriados.Count} pedidos enviados).",
            TipoEvento.Garcom);
        return resultado;
    }

    private ResultadoCozinheiro ExecutarCozinheiroSeguro(
        int id,
        BlockingCollection<Pedido> balcao,
        SemaphoreSlim fornos,
        Func<int> entrarForno,
        Func<int> sairForno,
        Estoque estoque,
        Caixa caixa,
        UtensiliosCozinha utensilios)
    {
        string nome = $"Cozinheiro-{id}";
        var resultado = new ResultadoCozinheiro { Autor = nome };
        _logger.Registrar(nome, "Entrou na cozinha aguardando pedidos (BlockingCollection).", TipoEvento.Cozinheiro);

        // GetConsumingEnumerable() bloqueia sem busy-waiting e encerra sozinho após CompleteAdding()
        foreach (var pedido in balcao.GetConsumingEnumerable())
        {
            pedido.CozinheiroResponsavel = nome;
            pedido.VezesPego++;
            pedido.Status = StatusPedido.EmPreparo;

            _logger.Registrar(
                nome,
                $"Retirou pedido {pedido} do balcão seguro (restam {balcao.Count}/{_capacidadeBalcao}).",
                TipoEvento.Cozinheiro);

            if (!estoque.TentarConsumirComLock(pedido, nome))
            {
                resultado.PedidosRecusadosSemEstoque++;
                continue;
            }

            // Pratos que usam utensílios (corte/montagem): ordem global fixa Tábua -> Faca (zero deadlock)
            utensilios.UsarComOrdemFixa(pedido, nome);

            int tempoPreparo = Random.Shared.Next(
                pedido.Prato.TempoPreparoMinMs,
                pedido.Prato.TempoPreparoMaxMs + 1);

            bool usaForno = pedido.Prato.Nome is "Pizza Margherita" or "Lasanha Bolonhesa";
            if (usaForno)
            {
                fornos.Wait();
                try
                {
                    int ocupacao = entrarForno();
                    _logger.Registrar(
                        nome,
                        $"Colocou {pedido} no forno ({ocupacao}/{_quantidadeFornos}) por {tempoPreparo} ms...",
                        TipoEvento.Cozinheiro);
                    Thread.Sleep(tempoPreparo);
                }
                finally
                {
                    int restante = sairForno();
                    fornos.Release();
                    _logger.Registrar(
                        nome,
                        $"Retirou #{pedido.Codigo} do forno (fornos ocupados: {restante}/{_quantidadeFornos}).",
                        TipoEvento.Cozinheiro);
                }
            }
            else
            {
                _logger.Registrar(
                    nome,
                    $"Finalizando preparo de {pedido} na chapa/bancada ({tempoPreparo} ms)...",
                    TipoEvento.Cozinheiro);
                Thread.Sleep(tempoPreparo);
            }

            pedido.Status = StatusPedido.Pronto;
            resultado.PedidosPreparados.Add(pedido);
            resultado.FaturamentoEsperadoLocal += pedido.Prato.Preco;

            caixa.RegistrarVendaComLock(pedido, nome);
        }

        _logger.Registrar(
            nome,
            $"Finalizou turno ({resultado.PedidosPreparados.Count} pratos preparados).",
            TipoEvento.Cozinheiro);
        return resultado;
    }

    private RelatorioSimulacao GerarRelatorio(
        ResultadoGarcom[] resultadosGarcons,
        ResultadoCozinheiro[] resultadosCozinheiros,
        Estoque estoque,
        Caixa caixa,
        TimeSpan duracao,
        TimeSpan cpuConsumido)
    {
        var todosCriados = resultadosGarcons.SelectMany(g => g.PedidosCriados).ToList();
        var todosPreparos = resultadosCozinheiros.SelectMany(c => c.PedidosPreparados).ToList();
        var codigosPreparadosUnicos = todosPreparos.Select(p => p.Codigo).ToHashSet();

        return new RelatorioSimulacao
        {
            TituloSolucao = $"SOLUÇÃO IDEAL ({_quantidadeCozinheiros} COZINHEIRO(S) • BLOCKINGCOLLECTION)",
            ProblemaAlvo = "Nenhum (concorrência segura, sem deadlock e sem espera ocupada)",
            DuracaoRelogio = duracao,
            TempoCpuConsumido = cpuConsumido,
            CapacidadeBalcao = _capacidadeBalcao,
            PedidosCriados = todosCriados.Count,
            PratosFinalizadosTotal = todosPreparos.Count,
            PedidosUnicosFinalizados = codigosPreparadosUnicos.Count,
            PedidosRecusadosSemEstoque = resultadosCozinheiros.Sum(c => c.PedidosRecusadosSemEstoque),
            VendasEsperadas = todosPreparos.Count,
            VendasRegistradasCaixa = caixa.VendasRegistradas,
            FaturamentoEsperado = resultadosCozinheiros.Sum(c => c.FaturamentoEsperadoLocal),
            FaturamentoRegistradoCaixa = caixa.FaturamentoTotal,
            EstoqueFinal = estoque.ObterSaldosFinais(),
            VendasPorPrato = caixa.ObterVendasPorPrato()
        };
    }
}
