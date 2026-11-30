using System.Text;
using RestauranteConcorrente.Solutions;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

Func<ISolucaoSimulacao>[] fabricasSolucoes =
[
    () => new SolucaoIngenua1(),
    () => new SolucaoIngenua2(),
    () => new SolucaoIngenua3(),
    () => new SolucaoIdeal()
];

const int OpcaoComparacao = 5;

// Permite execução direta via argumento CLI (ex.: "dotnet run -- 4" ou "dotnet run -- 5")
if (args.Length > 0 && int.TryParse(args[0], out int opcaoCli))
{
    if (opcaoCli >= 1 && opcaoCli <= fabricasSolucoes.Length)
    {
        await fabricasSolucoes[opcaoCli - 1]().ExecutarAsync();
        return;
    }

    if (opcaoCli == OpcaoComparacao)
    {
        await new ComparadorDesempenho().ExecutarAsync();
        return;
    }
}

while (true)
{
    ExibirMenu(fabricasSolucoes);
    Console.Write("Escolha uma opção: ");
    string? entrada = Console.ReadLine()?.Trim();

    if (entrada is null || entrada == "0")
    {
        Console.WriteLine("\nEncerrando o Restaurante Concorrente. Até logo!");
        break;
    }

    if (int.TryParse(entrada, out int opcao) && opcao >= 1 && opcao <= OpcaoComparacao)
    {
        Console.WriteLine();
        if (opcao == OpcaoComparacao)
        {
            await new ComparadorDesempenho().ExecutarAsync();
        }
        else
        {
            var solucao = fabricasSolucoes[opcao - 1]();
            await solucao.ExecutarAsync();
        }

        if (!Console.IsInputRedirected)
        {
            Console.WriteLine("\nPressione ENTER para voltar ao menu...");
            Console.ReadLine();
        }
        else
        {
            Console.WriteLine();
        }
    }
    else
    {
        var corOriginal = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\nOpção inválida: '{entrada}'. Informe um número entre 0 e {OpcaoComparacao}.\n");
        Console.ForegroundColor = corOriginal;
    }
}

static void ExibirMenu(Func<ISolucaoSimulacao>[] fabricas)
{
    var corOriginal = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("================================================================================");
    Console.WriteLine("             RESTAURANTE CONCORRENTE — TRABALHO N3 (C# / .NET 10)               ");
    Console.WriteLine("             Desenvolvimento de Software para Concorrência                      ");
    Console.WriteLine("================================================================================");
    Console.ForegroundColor = corOriginal;

    foreach (var fabrica in fabricas)
    {
        var info = fabrica();
        Console.ForegroundColor = info.Numero == 4 ? ConsoleColor.Green : ConsoleColor.Yellow;
        Console.Write($"  [{info.Numero}] ");
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine(info.Titulo);
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"      {(info.Numero == 4 ? "Resultado" : "Problema")}: {info.ProblemaDemonstrado}");
    }

    Console.ForegroundColor = ConsoleColor.Magenta;
    Console.Write($"  [{OpcaoComparacao}] ");
    Console.ForegroundColor = ConsoleColor.White;
    Console.WriteLine("Comparação de Desempenho (Ingênua 3 vs. Ideal 1 Coz. vs. Ideal 4 Coz.)");
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine("      Benchmark: mede relógio, CPU consumida, spins eliminados e speedup paralelo");

    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.Write("  [0] ");
    Console.ForegroundColor = ConsoleColor.White;
    Console.WriteLine("Sair");

    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("================================================================================");
    Console.ForegroundColor = corOriginal;
}
