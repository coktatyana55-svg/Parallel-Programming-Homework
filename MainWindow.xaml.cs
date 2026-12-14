using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace ParallelProgrammingHomework;

public partial class MainWindow : Window
{
    private CancellationTokenSource? analysis;
    private string? lastMoveReport;

    public MainWindow()
    {
        InitializeComponent();
        Closing += (_, e) =>
        {
            if (!MoveButton.IsEnabled)
            {
                e.Cancel = true;
                MessageBox.Show("Дочекайтеся завершення перенесення файлів.");
            }
        };
        Closed += (_, _) => analysis?.Cancel();
    }

    /*
    Завдання 1
    Створіть віконний додаток, що використовує механізм завдань (клас Task).
    Користувач вводить у текстове поле деякий текст. Після натискання на кнопку
    додаток має проаналізувати текст і вивести звіт. Звіт містить інформацію про:
    - Кількість речень.
    - Кількість символів.
    - Кількість слів.
    - Кількість питальних речень.
    - Кількість речень оклику.
    Звіт залежно від вибору користувача відображається на екрані або зберігається у файл.
    */
    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        string text = InputText.Text;
        bool[] selected =
        [
            SentencesCheck.IsChecked == true, CharactersCheck.IsChecked == true,
            WordsCheck.IsChecked == true, QuestionsCheck.IsChecked == true,
            ExclamationsCheck.IsChecked == true
        ];
        if (!selected.Any(value => value))
        {
            MessageBox.Show("Виберіть показники для звіту.");
            return;
        }

        string? outputPath = null;
        if (FileRadio.IsChecked == true)
        {
            var dialog = new SaveFileDialog { Filter = "Текстові файли (*.txt)|*.txt", FileName = "report.txt" };
            if (dialog.ShowDialog() != true) return;
            outputPath = dialog.FileName;
        }
        else if (ScreenRadio.IsChecked != true) return;

        using var current = new CancellationTokenSource();
        analysis = current;
        AnalyzeButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        AnalysisStatus.Text = "Аналіз...";
        TextReport.Clear();

        try
        {
            string report = await Task.Run(() => BuildReport(HomeworkTasks.Analyze(text, current.Token), selected), current.Token);
            current.Token.ThrowIfCancellationRequested();
            if (outputPath == null)
                TextReport.Text = report;
            else
                await File.WriteAllTextAsync(outputPath, report, current.Token);

            AnalysisStatus.Text = outputPath == null ? "Аналіз завершено" : "Звіт збережено";
        }
        catch (OperationCanceledException)
        {
            AnalysisStatus.Text = "Аналіз зупинено";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AnalysisStatus.Text = ex.Message;
        }
        finally
        {
            analysis = null;
            AnalyzeButton.IsEnabled = true;
            StopButton.IsEnabled = false;
        }
    }

    /*
    Завдання 2
    Додайте до першого завдання можливість зупинки та повторного запуску аналізу тексту.
    */
    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        analysis?.Cancel();
        StopButton.IsEnabled = false;
    }

    /*
    Завдання 3
    Додайте до першого завдання можливість вибору типу інформації, що поміщається
    у звіт. Наприклад, користувач може вибрати, що його цікавить тільки кількість
    речень і слів.
    */
    private static string BuildReport(TextMetrics metrics, bool[] selected)
    {
        string[] labels =
        [
            "Кількість речень", "Кількість символів", "Кількість слів",
            "Кількість питальних речень", "Кількість речень оклику"
        ];
        int[] values = [metrics.Sentences, metrics.Characters, metrics.Words, metrics.Questions, metrics.Exclamations];
        return string.Join(Environment.NewLine, labels.Select((label, index) => (label, index))
            .Where(item => selected[item.index])
            .Select(item => $"{item.label}: {values[item.index]}"));
    }

    /*
    Завдання 4
    Створіть віконний додаток, що використовує механізм завдань (клас Task).
    Користувач вводить шлях до директорії джерела і директорії приймача.
    Додаток перевіряє джерело на наявність файлів двійників.
    Усі оригінальні файли переносяться в приймач.
    */
    private async void Move_Click(object sender, RoutedEventArgs e)
    {
        string source = SourcePath.Text.Trim();
        string destination = DestinationPath.Text.Trim();
        if (!Directory.Exists(source) || string.IsNullOrWhiteSpace(destination))
        {
            MessageBox.Show("Вкажіть директорії джерела та приймача.");
            return;
        }

        if (MessageBox.Show("Перенести оригінальні файли? Двійники залишаться у джерелі.",
            "Перенесення файлів", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;

        MoveButton.IsEnabled = false;
        SaveMoveReportButton.IsEnabled = false;
        MoveStatus.Text = "Перенесення...";
        MoveReport.Clear();
        lastMoveReport = null;
        try
        {
            lastMoveReport = await Task.Run(() => HomeworkTasks.MoveOriginals(source, destination, CancellationToken.None));
            MoveReport.Text = lastMoveReport;
            MoveStatus.Text = "Операцію завершено";
            SaveMoveReportButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            MoveStatus.Text = ex.Message;
        }
        finally { MoveButton.IsEnabled = true; }
    }

    /*
    Завдання 5
    Додайте до четвертого завдання можливість генерації звіту про виконані дії.
    */
    private async void SaveMoveReport_Click(object sender, RoutedEventArgs e)
    {
        var report = lastMoveReport;
        if (report == null) return;
        var dialog = new SaveFileDialog { Filter = "Текстові файли (*.txt)|*.txt", FileName = "move-report.txt" };
        if (dialog.ShowDialog() != true) return;

        SaveMoveReportButton.IsEnabled = false;
        try
        {
            await File.WriteAllTextAsync(dialog.FileName, report);
            MoveStatus.Text = "Звіт збережено";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MoveStatus.Text = ex.Message;
        }
        finally { SaveMoveReportButton.IsEnabled = lastMoveReport != null; }
    }

    private void SelectSource_Click(object sender, RoutedEventArgs e) => SelectFolder(SourcePath);
    private void SelectDestination_Click(object sender, RoutedEventArgs e) => SelectFolder(DestinationPath);

    private static void SelectFolder(System.Windows.Controls.TextBox box)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog() == true)
            box.Text = dialog.FolderName;
    }
}
