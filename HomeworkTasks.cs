using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ParallelProgrammingHomework;

internal record TextMetrics(int Sentences, int Characters, int Words, int Questions, int Exclamations);

internal static class HomeworkTasks
{
    public static TextMetrics Analyze(string text, CancellationToken token)
    {
        int words = 0, sentences = 0, questions = 0, exclamations = 0;
        bool hasText = false, inWord = false;

        for (int i = 0; i < text.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            char current = text[i];

            bool connector = (current == '\'' || current == '’' || current == '-') &&
                             inWord && i + 1 < text.Length && char.IsLetterOrDigit(text[i + 1]);
            if (char.IsLetterOrDigit(current) || connector)
            {
                if (!inWord) words++;
                inWord = true;
                hasText = true;
            }
            else
            {
                inWord = false;
            }

            if (current is not ('.' or '?' or '!')) continue;
            if (current == '.' && i > 0 && i + 1 < text.Length &&
                char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]))
                continue;

            bool question = false, exclamation = false;
            while (i < text.Length && text[i] is ('.' or '?' or '!'))
            {
                token.ThrowIfCancellationRequested();
                question |= text[i] == '?';
                exclamation |= text[i] == '!';
                i++;
            }
            i--;
            if (hasText)
            {
                sentences++;
                if (question) questions++;
                if (exclamation) exclamations++;
            }
            hasText = false;
        }

        if (hasText) sentences++;
        return new TextMetrics(sentences, text.Length, words, questions, exclamations);
    }

    public static string MoveOriginals(string source, string destination, CancellationToken token)
    {
        source = Path.GetFullPath(source);
        destination = Path.GetFullPath(destination);
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException("Директорія джерела не існує.");
        if (IsInside(source, destination) || IsInside(destination, source))
            throw new ArgumentException("Оберіть різні директорії, які не вкладені одна в одну.");

        Directory.CreateDirectory(destination);
        var report = new StringBuilder();
        var originals = new Dictionary<(long Length, string Hash), string>();
        int moved = 0, duplicates = 0, errors = 0;

        var folders = new Stack<string>();
        var files = new List<string>();
        folders.Push(source);

        while (folders.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string directory = folders.Pop();
            try
            {
                files.AddRange(Directory.EnumerateFiles(directory));
                foreach (string subdirectory in Directory.EnumerateDirectories(directory))
                {
                    if ((File.GetAttributes(subdirectory) & FileAttributes.ReparsePoint) == 0)
                        folders.Push(subdirectory);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors++;
                report.AppendLine($"Помилка доступу: {directory}: {ex.Message}");
            }
        }

        foreach (string file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                {
                    report.AppendLine($"Пропущено посилання: {file}");
                    continue;
                }

                long length;
                string hash;
                using (var input = File.OpenRead(file))
                {
                    length = input.Length;
                    using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    byte[] buffer = new byte[65536];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        sha.AppendData(buffer, 0, read);
                    }
                    hash = Convert.ToHexString(sha.GetHashAndReset());
                }

                var key = (length, hash);
                if (originals.TryGetValue(key, out string? original))
                {
                    duplicates++;
                    report.AppendLine($"Двійник залишено: {file} (оригінал: {original})");
                    continue;
                }

                string target = Path.Combine(destination, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                target = AvailablePath(target);
                token.ThrowIfCancellationRequested();
                File.Move(file, target);
                originals.Add(key, target);
                moved++;
                report.AppendLine($"Перенесено: {file} → {target}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors++;
                report.AppendLine($"Помилка: {file}: {ex.Message}");
            }
        }

        report.AppendLine();
        report.AppendLine($"Перенесено оригіналів: {moved}");
        report.AppendLine($"Знайдено двійників: {duplicates}");
        report.AppendLine($"Помилок: {errors}");
        return report.ToString();
    }

    private static bool IsInside(string directory, string other)
    {
        string relative = Path.GetRelativePath(directory, other);
        return !Path.IsPathRooted(relative) && relative != ".." &&
               !relative.StartsWith(".." + Path.DirectorySeparatorChar);
    }

    private static string AvailablePath(string target)
    {
        string directory = Path.GetDirectoryName(target)!;
        string name = Path.GetFileNameWithoutExtension(target);
        string extension = Path.GetExtension(target);
        string candidate = target;
        for (int index = 1; File.Exists(candidate) || Directory.Exists(candidate); index++)
            candidate = Path.Combine(directory, $"{name}_{index}{extension}");
        return candidate;
    }
}
