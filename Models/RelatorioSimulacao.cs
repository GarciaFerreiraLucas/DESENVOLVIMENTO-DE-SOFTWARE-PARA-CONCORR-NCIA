using RestauranteConcorrente.Logging;

namespace RestauranteConcorrente.Models;

/// <summary>
/// Relatório final unificado de todas as soluções do cenário,
/// consolidando métricas de execução, contadores detalhados e as
/// 3 verificações automáticas impressas como [OK] ou [ERRO].
/// </summary>
public sealed class RelatorioSimulacao
{
    public required string TituloSolucao { get; init; }
    public required string ProblemaAlvo { get; init; }
    public required TimeSpan DuracaoRelogio { get; init; }
    public required TimeSpan TempoCpuConsumido { get; init; }

    public int CapacidadeBalcao { get; init; }
    public int PedidosCriados { get; init; }
    public int PratosFinalizadosTotal { get; init; }
    public int PedidosUnicosFinalizados { get; init; }
    public int PedidosRecusadosSemEstoque { get; init; }
    public int PedidosNaoAtendidosOuRestantes { get; init; }

    public int VendasEsperadas { get; init; }
    public int VendasRegistradasCaixa { get; init; }
    public decimal FaturamentoEsperado { get; init; }
    public decimal FaturamentoRegistradoCaixa { get; init; }
    public required IReadOnlyDictionary<string, int> EstoqueFinal { get; init; }
    public IReadOnlyDictionary<string, int> VendasPorPrato { get; init; } = new Dictionary<string, int>();

    // Contadores de problemas de concorrência
    public int PedidosDuplicados { get; init; }
    public IReadOnlyList<string> DetalhePedidosDuplicados { get; init; } = [];
    public IReadOnlyList<string> PedidosPerdidos { get; init; } = [];
    public int EstourosCapacidadeBalcao { get; init; }
    public int ExcecoesAcessoConcorrente { get; init; }
    public int OcorrenciasEstoqueNegativo { get; init; }
    public int LostUpdatesCaixa { get; init; }
    public int DeadlocksDetectados { get; init; }
    public int BloqueiosCascataDeadlock { get; init; }
    public int PedidosTravadosDeadlock { get; init; }
    public long IteracoesEsperaOcupada { get; init; }

    // -------------------------------------------------------------------------
    // As 3 Verificações Automáticas do Relatório ([OK] ou [ERRO])
    // -------------------------------------------------------------------------

    /// <summary>
    /// Verificação 1: Integridade dos pedidos (zero perda, zero duplicidade,
    /// zero estouro do balcão, zero exceção e balanço exato de pedidos).
    /// </summary>
    public bool Verificacao1IntegridadePedidosOk =>
        PedidosCriados > 0 &&
        PedidosCriados == (PedidosUnicosFinalizados + PedidosRecusadosSemEstoque) &&
        PratosFinalizadosTotal == PedidosUnicosFinalizados &&
        PedidosDuplicados == 0 &&
        DetalhePedidosDuplicados.Count == 0 &&
        PedidosPerdidos.Count == 0 &&
        PedidosNaoAtendidosOuRestantes == 0 &&
        EstourosCapacidadeBalcao == 0 &&
        ExcecoesAcessoConcorrente == 0;

    /// <summary>
    /// Verificação 2: Consistência financeira e de estoque (faturamento exato,
    /// vendas exatas no caixa e nenhum ingrediente com estoque negativo).
    /// </summary>
    public bool Verificacao2FinanceiroEstoqueOk =>
        FaturamentoEsperado == FaturamentoRegistradoCaixa &&
        VendasEsperadas == VendasRegistradasCaixa &&
        LostUpdatesCaixa == 0 &&
        OcorrenciasEstoqueNegativo == 0 &&
        EstoqueFinal.Values.All(qtd => qtd >= 0);

    /// <summary>
    /// Verificação 3: Eficiência e liveness (zero deadlock circular, zero
    /// bloqueio em cascata e zero espera ocupada/busy-waiting).
    /// </summary>
    public bool Verificacao3EficienciaLivenessOk =>
        DeadlocksDetectados == 0 &&
        BloqueiosCascataDeadlock == 0 &&
        PedidosTravadosDeadlock == 0 &&
        IteracoesEsperaOcupada == 0;

    public bool TodasVerificacoesOk =>
        Verificacao1IntegridadePedidosOk &&
        Verificacao2FinanceiroEstoqueOk &&
        Verificacao3EficienciaLivenessOk;

    public double PercentualCpuMedio =>
        DuracaoRelogio.TotalMilliseconds > 0
            ? (TempoCpuConsumido.TotalMilliseconds / DuracaoRelogio.TotalMilliseconds) * 100.0
            : 0.0;

    public void Exibir(EventLogger logger)
    {
        decimal diferencaFaturamento = FaturamentoEsperado - FaturamentoRegistradoCaixa;
        var ingredientesNegativos = EstoqueFinal.Where(kv => kv.Value < 0).ToList();

        logger.Linha("");
        logger.Linha("================================================================================", ConsoleColor.Magenta);
        logger.Linha($"  RELATÓRIO FINAL — {TituloSolucao}", ConsoleColor.Magenta);
        logger.Linha($"  Alvo: {ProblemaAlvo}", ConsoleColor.Gray);
        logger.Linha("================================================================================", ConsoleColor.Magenta);
        logger.Linha($"Tempo de execução (relógio) ........: {DuracaoRelogio.TotalSeconds:F2} s");
        logger.Linha($"Tempo de CPU consumido .............: {TempoCpuConsumido.TotalSeconds:F3} s ({PercentualCpuMedio:F0}% de uso médio de CPU)");
        logger.Linha($"Pedidos criados pelos garçons ......: {PedidosCriados}");
        logger.Linha($"Pratos finalizados .................: {PratosFinalizadosTotal} ({PedidosUnicosFinalizados} pedidos únicos)");
        logger.Linha($"Pedidos recusados (sem estoque) ....: {PedidosRecusadosSemEstoque}");
        if (PedidosNaoAtendidosOuRestantes > 0)
        {
            logger.Linha($"Pedidos não atendidos / travados ...: {PedidosNaoAtendidosOuRestantes}");
        }
        if (VendasPorPrato.Count > 0)
        {
            logger.Linha($"Vendas por prato ...................: {string.Join(" | ", VendasPorPrato.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"))}");
        }
        logger.Linha($"Vendas esperadas x Caixa ...........: {VendasEsperadas} esperadas | {VendasRegistradasCaixa} registradas");
        logger.Linha($"Faturamento esperado ...............: R$ {FaturamentoEsperado:F2}");
        logger.Linha($"Faturamento registrado no Caixa ....: R$ {FaturamentoRegistradoCaixa:F2}");
        logger.Linha($"Estoque final ......................: {string.Join(" | ", EstoqueFinal.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"))}");
        logger.Linha("");
        logger.Linha("CONTADORES DETALHADOS:", ConsoleColor.White);

        string detalheDup = DetalhePedidosDuplicados.Count > 0
            ? $" [{string.Join(", ", DetalhePedidosDuplicados)}]"
            : string.Empty;

        ImprimirContador(
            logger,
            PedidosDuplicados == 0 && DetalhePedidosDuplicados.Count == 0,
            "Race Condition (duplicidade) ...: 0 ocorrências.",
            $"Race Condition (duplicidade) ...: {Math.Max(PedidosDuplicados, DetalhePedidosDuplicados.Count)} ocorrência(s){detalheDup}.");

        ImprimirContador(
            logger,
            PedidosPerdidos.Count == 0,
            "Pedidos perdidos no balcão .....: 0 pedidos perdidos.",
            $"Pedidos perdidos no balcão .....: {PedidosPerdidos.Count} [{string.Join(", ", PedidosPerdidos)}].");

        ImprimirContador(
            logger,
            EstourosCapacidadeBalcao == 0,
            $"Capacidade do balcão (<= {CapacidadeBalcao}) .....: 0 estouros.",
            $"Capacidade do balcão (> {CapacidadeBalcao}) ......: {EstourosCapacidadeBalcao} estouro(s).");

        ImprimirContador(
            logger,
            ExcecoesAcessoConcorrente == 0,
            "Exceções em coleção compartilhada: 0 exceções.",
            $"Exceções em coleção compartilhada: {ExcecoesAcessoConcorrente} ocorrência(s).");

        ImprimirContador(
            logger,
            ingredientesNegativos.Count == 0 && OcorrenciasEstoqueNegativo == 0,
            "Estoque negativo (check-then-act): 0 ocorrências.",
            $"Estoque negativo (check-then-act): {OcorrenciasEstoqueNegativo} ocorrência(s) [{string.Join(", ", ingredientesNegativos.Select(kv => $"{kv.Key}={kv.Value}"))}].");

        ImprimirContador(
            logger,
            diferencaFaturamento == 0 && LostUpdatesCaixa == 0,
            "Lost Update no Caixa ...........: 0 ocorrências (faturamento exato).",
            $"Lost Update no Caixa ...........: {LostUpdatesCaixa} ocorrência(s) | Diferença perdida: R$ {diferencaFaturamento:F2}.");

        ImprimirContador(
            logger,
            DeadlocksDetectados == 0 && PedidosTravadosDeadlock == 0,
            "Deadlock (espera circular) .....: 0 ocorrências.",
            $"Deadlock (espera circular) .....: {DeadlocksDetectados} thread(s) em deadlock | {BloqueiosCascataDeadlock} bloqueio(s) em cascata | {PedidosTravadosDeadlock} pedido(s) travado(s).");

        ImprimirContador(
            logger,
            IteracoesEsperaOcupada == 0,
            "Espera ocupada (busy-waiting) ..: 0 iterações desperdiçadas.",
            $"Espera ocupada (busy-waiting) ..: {IteracoesEsperaOcupada:N0} verificações inúteis em loop ({TempoCpuConsumido.TotalSeconds:F2} s de CPU queimada!).");

        logger.Linha("");
        logger.Linha("VERIFICAÇÕES AUTOMÁTICAS (3 REGRAS DE SEGURANÇA E LIVENESS):", ConsoleColor.Cyan);

        ImprimirVerificacaoAutomatica(
            logger,
            Verificacao1IntegridadePedidosOk,
            $"1. Integridade dos pedidos: criados ({PedidosCriados}) = finalizados únicos ({PedidosUnicosFinalizados}) + recusados ({PedidosRecusadosSemEstoque}), zero duplicidade/perda/estouro.",
            $"1. Integridade dos pedidos: criados={PedidosCriados}, finalizados={PratosFinalizadosTotal} (únicos={PedidosUnicosFinalizados}), recusados={PedidosRecusadosSemEstoque}, perdidos={PedidosPerdidos.Count}, travados/restantes={PedidosNaoAtendidosOuRestantes}, estouros={EstourosCapacidadeBalcao}.");

        ImprimirVerificacaoAutomatica(
            logger,
            Verificacao2FinanceiroEstoqueOk,
            $"2. Financeiro e estoque: caixa (R$ {FaturamentoRegistradoCaixa:F2}) = esperado (R$ {FaturamentoEsperado:F2}) e nenhum ingrediente negativo.",
            $"2. Financeiro e estoque: diferença no caixa = R$ {diferencaFaturamento:F2} (lost updates: {LostUpdatesCaixa}) | ocorrências de estoque negativo: {OcorrenciasEstoqueNegativo}.");

        ImprimirVerificacaoAutomatica(
            logger,
            Verificacao3EficienciaLivenessOk,
            "3. Eficiência e liveness: término automático limpo, zero deadlock e zero espera ocupada.",
            $"3. Eficiência e liveness: deadlocks={DeadlocksDetectados}, bloqueios em cascata={BloqueiosCascataDeadlock}, iterações de espera ocupada={IteracoesEsperaOcupada:N0}.");

        logger.Linha("");
        if (TodasVerificacoesOk)
        {
            logger.Linha("  RESULTADO GERAL: [OK] TODAS AS 3 VERIFICAÇÕES AUTOMÁTICAS PASSARAM!", ConsoleColor.Green);
        }
        else
        {
            logger.Linha("  RESULTADO GERAL: [ERRO] UMA OU MAIS VERIFICAÇÕES AUTOMÁTICAS FALHARAM!", ConsoleColor.Red);
        }
        logger.Linha("================================================================================", ConsoleColor.Magenta);
    }

    private static void ImprimirContador(EventLogger logger, bool ok, string mensagemOk, string mensagemErro)
    {
        if (ok)
        {
            logger.Linha($"  [OK]   {mensagemOk}", ConsoleColor.Green);
        }
        else
        {
            logger.Linha($"  [ERRO] {mensagemErro}", ConsoleColor.Red);
        }
    }

    private static void ImprimirVerificacaoAutomatica(EventLogger logger, bool ok, string mensagemOk, string mensagemErro)
    {
        if (ok)
        {
            logger.Linha($"  [OK]   {mensagemOk}", ConsoleColor.Green);
        }
        else
        {
            logger.Linha($"  [ERRO] {mensagemErro}", ConsoleColor.Red);
        }
    }
}
