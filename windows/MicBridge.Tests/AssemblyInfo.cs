using Xunit;

// Тесты локализации меняют текущий язык процесса и переменную MICBRIDGE_LANG — выполняем тесты последовательно.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
