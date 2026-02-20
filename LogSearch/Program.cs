using System;
using System.Text;
//using System.Text.RegularExpressions;

namespace LogSearch
{
    /// <summary>
    /// Класс MatchInfo для описания сущности "Информация о найденных совпадениях".
    /// Имеет три свойства: TargetPath, LineNumber, LineTextValue;
    /// </summary>
    class MatchInfo
    {
        public string TargetPath { get; set; } = "";
        public int LineNumber { get; set; }
        public string LineTextValue { get; set; } = "";
    }

    internal class Program
    {
        // 4 МБ, на случай если читать блоком.
        //private const int ChunkSize = 4 * 1024 * 1024;

        // Поддерживаемые расширения (без учёта регистра)
        private static readonly HashSet<string> SupportedExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ".log",
                ".txt"
            };

        static int Main(string[] args)
        {
            string helpInfo = "Usage: LogSearch <pattern> <targetPath> [ -i | --ignore-case ] \n" +
                "[ -h | --help ]";

            // Если аргументов нет — просто показать help
            if (args.Length == 0)
            {
                Console.WriteLine(helpInfo);
                return 0;
            }

            // Если запрошена справка
            if (args.Length == 1 &&
                (string.Equals(args[0], "-h", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(args[0], "--help", StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine(helpInfo);
                return 0;
            }

            // Если аргументов меньше двух — ошибка
            if (args.Length < 2)
            {
                Console.Error.WriteLine(helpInfo);
                return 1;
            }

            string patternText = args[0];
            string targetPath = args[1];

            bool ignoreCase = false;

            if (args.Length == 3)
            {
                var thirdArg = args[2];

                if (string.Equals(thirdArg, "-i", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(thirdArg, "--ignore-case", StringComparison.OrdinalIgnoreCase))
                {
                    ignoreCase = true;
                }
                else
                {
                    Console.Error.WriteLine($"Unexpected argument: {thirdArg}\n{helpInfo}");
                    return 1;
                }
            }

            if (args.Length > 3)
            {
                Console.Error.WriteLine(helpInfo);
                return 1;
            }


            if (string.IsNullOrWhiteSpace(patternText))
            {
                Console.Error.WriteLine("Pattern must not be empty or space.");
                return 1;
            }

            // Проверяем, что существует либо файл, либо директория
            if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
            {
                Console.Error.WriteLine($"Not found: '{targetPath}'");
                return 1;
            }

            var filesToSearch = new List<string>();

            try
            {
                if (File.Exists(targetPath))
                {
                    // Аргумент — файл: проверяем расширение
                    string fullPath = Path.GetFullPath(targetPath);
                    string ext = Path.GetExtension(fullPath);

                    if (!IsSupportedExtension(ext))
                    {
                        Console.Error.WriteLine(
                            $"Unsupported file extension '{ext}' for file '{fullPath}'. " +
                            $"Supported extensions: {string.Join(", ", SupportedExtensions)}");
                        return 1;
                    }

                    filesToSearch.Add(fullPath);
                }
                else if (Directory.Exists(targetPath))
                {
                    // Аргумент - директория
                    var dirInfo = new DirectoryInfo(targetPath);

                    foreach (var fi in dirInfo.GetFiles("*", SearchOption.TopDirectoryOnly))
                    {
                        if (IsSupportedExtension(fi.Extension))
                        {
                            filesToSearch.Add(fi.FullName);
                        }
                        // иначе игнорируем этот файл
                    }

                    var subdirs = dirInfo.GetDirectories("*", SearchOption.TopDirectoryOnly);
                    if (subdirs.Length > 0)
                    {
                        Console.Error.WriteLine(
                            $"[WARN] Found {subdirs.Length} subdirectories inside '{dirInfo.FullName}', they will be ignored.");
                    }

                    if (filesToSearch.Count == 0)
                    {
                        Console.Error.WriteLine(
                            $"No supported files ({string.Join(", ", SupportedExtensions)}) found in directory '{dirInfo.FullName}'.");
                        return 1;
                    }
                }

                if (filesToSearch.Count == 0)
                {
                    Console.Error.WriteLine("No files to search in.\n");
                    return 0;
                }

                var allMatches = new List<MatchInfo>();

                foreach (var file in filesToSearch)
                {
                    try
                    {
                        var matchesInFile = SearchFile(file, patternText, ignoreCase);
                        allMatches.AddRange(matchesInFile);
                    }
                    catch (Exception exFile)
                    {
                        Console.Error.WriteLine($"[WARN] Failed to search in file '{file}': {exFile.Message}");
                    }
                }

                // Отображать, сколько совпадений найдено
                Console.WriteLine($"{allMatches.Count} matches were found:");

                foreach (var match in allMatches)
                {
                    Console.WriteLine($"{match.TargetPath}:{match.LineNumber}:{match.LineTextValue}");
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }

            return 0;
        }

        /// <summary>
        /// Метод для проверки, входит ли расширение файла в список поддерживаемых SupportedExtensions
        /// </summary>
        /// <param name="ext"></param>
        /// <returns></returns>
        private static bool IsSupportedExtension(string? extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
                return false;

            return SupportedExtensions.Contains(extension);
        }


        /// <summary>
        /// Метод для поиска совпадений в тексте файла по заданному шаблону
        /// </summary>
        /// <param name="filePath">Директория</param>
        /// <param name="pattern">шаблон</param>
        /// <param name="ignoreCase">Игнорирование регистра</param>
        /// <returns></returns>
        private static List<MatchInfo> SearchFile(string filePath, string pattern, bool ignoreCase)
        {
            // Вариативно. Надо пересмотреть.
            Encoding encoding = Encoding.UTF8;

            var comparison = ignoreCase
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            var result = new List<MatchInfo>();

            using (var fs = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 1024 * 1024,
                options: FileOptions.SequentialScan))
            using (var reader = new StreamReader(
                fs,
                encoding,
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 1024 * 1024))
            {
                string? line;
                int lineNumber = 0;

                // Читаем файл построчно, пока не настанет null
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;

                    // index - позиция в тексте, 0 = самый первый (слева) символ.
                    // После совпадения следующий поиск начинаем с позиции index + pattern.Length.
                    for (int index = line.IndexOf(pattern, 0, comparison); 
                        index >= 0; 
                        index = line.IndexOf(pattern, index + pattern.Length, comparison))
                    {
                        result.Add(new MatchInfo
                        {
                            TargetPath = filePath,
                            LineNumber = lineNumber,
                            LineTextValue = line
                        });
                    }

                }
            }

            return result;
        }
    }
}
