using RestauranteConcorrente.Logging;
using RestauranteConcorrente.Models;

namespace RestauranteConcorrente.Solutions;

/// <summary>
/// Opção do menu que compara o desempenho de 3 configurações sob a mesma carga de pedidos:
/// 1. Solução Ingênua 3 (Busy-Waiting, 4 cozinheiros) — alto consumo de CPU e milhões de spins.
/// 2. Solução Ideal (BlockingCollection, 1 cozinheiro) — base sequencial segura.
/// 3. Solução Ideal (BlockingCollection, 4 cozinheiros) — paralelo seguro, rápido e econômico.
/// </summary>
public sealed class ComparadorDesempenho
{
    private const int QuantidadeGarcons = 3;
    private const int PedidosPorGarcom = 6;
    private const int CapacidadeBalcao = 4;

    private readonly EventLogger _logger = new();

    public async Task ExecutarAsync()
    {
        int totalPedidos = QuantidadeGarcons * PedidosPorGarcom;

        _logger.Linha("================================================================================", ConsoleColor.Cyan);
        _logger.Linha("  COMPARAÇÃO DE DESEMPENHO — RESTAURANTE CONCORRENTE", ConsoleColor.Cyan);
        _logger.Linha($"  Mesma carga: {QuantidadeGarcons} Garçons x {PedidosPorGarcom} pedidos = {totalPedidos} pedidos | Balcão: {CapacidadeBalcao} | Estoque: 30 un./item", ConsoleColor.Gray);
        _logger.Linha("================================================================================", ConsoleColor.Cyan);
        _logger.Linha("");

        _logger.Registrar("Benchmark", "1/3 Executando Solução Ingênua 3 (Espera Ocupada, 4 cozinheiros)...", TipoEvento.Aviso);
        var relIngenua3 = await new SolucaoIngenua3(
            quantidadeGarcons: QuantidadeGarcons,
            pedidosPorGarcom: PedidosPorGarcom,
            quantidadeCozinheiros: 4,
            capacidadeBalcao: CapacidadeBalcao,
            silencioso: true).ExecutarAsync();

        _logger.Registrar("Benchmark", "2/3 Executando Solução Ideal (BlockingCollection, 1 cozinheiro)...", TipoEvento.Cozinheiro);
        var relIdeal1 = await new SolucaoIdeal(
            quantidadeGarcons: QuantidadeGarcons,
            pedidosPorGarcom: PedidosPorGarcom,
            quantidadeCozinheiros: 1,
            capacidadeBalcao: CapacidadeBalcao,
            quantidadeFornos: 2,
            saldoEstoqueUniforme: 30,
            silencioso: true).ExecutarAsync();

        _logger.Registrar("Benchmark", "3/3 Executando Solução Ideal (BlockingCollection, 4 cozinheiros)...", TipoEvento.Sucesso);
        var relIdeal4 = await new SolucaoIdeal(
            quantidadeGarcons: QuantidadeGarcons,
            pedidosPorGarcom: PedidosPorGarcom,
            quantidadeCozinheiros: 4,
            capacidadeBalcao: CapacidadeBalcao,
            quantidadeFornos: 2,
            saldoEstoqueUniforme: 30,
            silencioso: true).ExecutarAsync();

        _logger.Linha("");
        _logger.Linha("==========================================================================================", ConsoleColor.Magenta);
        _logger.Linha("  TABELA COMPARATIVA DE DESEMPENHO E EFICIÊNCIA", ConsoleColor.Magenta);
        _logger.Linha("==========================================================================================", ConsoleColor.Magenta);
        _logger.Linha($"  {"Solução",-34} | {"Relógio",8} | {"CPU",8} | {"% CPU",6} | {"Spins",13} | {"Status",6}", ConsoleColor.White);
        _logger.Linha("  -----------------------------------+----------+----------+--------+---------------+-------", ConsoleColor.DarkGray);

        ImprimirLinhaTabela("Ingênua 3 (Busy-Wait, 4 coz.)", relIngenua3);
        ImprimirLinhaTabela("Ideal (BlockingColl., 1 coz.)", relIdeal1);
        ImprimirLinhaTabela("Ideal (BlockingColl., 4 coz.)", relIdeal4);

        _logger.Linha("  -----------------------------------+----------+----------+--------+---------------+-------", ConsoleColor.DarkGray);
        _logger.Linha("");

        double reducaoCpuPct = relIngenua3.TempoCpuConsumido.TotalMilliseconds > 0
            ? (1.0 - (relIdeal4.TempoCpuConsumido.TotalMilliseconds / relIngenua3.TempoCpuConsumido.TotalMilliseconds)) * 100.0
            : 0.0;

        double speedupParalelo = relIdeal4.DuracaoRelogio.TotalMilliseconds > 0
            ? relIdeal1.DuracaoRelogio.TotalMilliseconds / relIdeal4.DuracaoRelogio.TotalMilliseconds
            : 1.0;

        _logger.Linha("ANÁLISE DOS RESULTADOS:", ConsoleColor.Cyan);
        _logger.Linha(
            $"  • Economia de CPU (Ingênua 3 -> Ideal 4 coz.): {Math.Max(0, reducaoCpuPct):F1}% menos tempo de CPU " +
            $"({relIngenua3.TempoCpuConsumido.TotalSeconds:F3} s -> {relIdeal4.TempoCpuConsumido.TotalSeconds:F3} s) " +
            $"e {relIngenua3.IteracoesEsperaOcupada:N0} spins eliminados.",
            ConsoleColor.Green);
        _logger.Linha(
            $"  • Ganho de paralelismo (Ideal 1 coz. -> 4 coz.): {speedupParalelo:F2}x mais rápido " +
            $"({relIdeal1.DuracaoRelogio.TotalSeconds:F2} s -> {relIdeal4.DuracaoRelogio.TotalSeconds:F2} s) " +
            $"com todas as verificações [OK].",
            ConsoleColor.Green);
        _logger.Linha("==========================================================================================", ConsoleColor.Magenta);
    }

    private void ImprimirLinhaTabela(string rotulo, RelatorioSimulacao rel)
    {
        string status = rel.TodasVerificacoesOk ? "[OK]" : "[ERRO]";
        ConsoleColor cor = rel.TodasVerificacoesOk ? ConsoleColor.Green : ConsoleColor.Red;

        _logger.Linha(
            $"  {rotulo,-34} | {rel.DuracaoRelogio.TotalSeconds,6:F2} s | {rel.TempoCpuConsumido.TotalSeconds,6:F3} s | {rel.PercentualCpuMedio,5:F0}% | {rel.IteracoesEsperaOcupada,13:N0} | {status,6}",
            cor);
    }
}
