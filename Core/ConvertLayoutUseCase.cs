using System.Threading;
using System.Threading.Tasks;

namespace Core;

public sealed class ConvertLayoutUseCase
{
    private readonly IClipboardService _clip;
    private readonly IInputService _input;
    private readonly IFocusService _focus;
    private readonly ILayoutConversionService _converter;
    private readonly KeyboardOptions _options;

    public ConvertLayoutUseCase(
        IClipboardService clip, 
        IInputService input, 
        IFocusService focus,
        ILayoutConversionService converter,
        KeyboardOptions options)
    {
        _clip = clip;
        _input = input;
        _focus = focus;
        _converter = converter;
        _options = options;
    }

    public async Task RunAsync(bool autoSelect, CancellationToken ct)
    {
        // 1. Сбрасываем модификаторы и очищаем буфер
        _input.SendReleaseModifiers();
        await Task.Delay(50, ct);
        
        var before = await _clip.ReadTextAsync();
        await _clip.WriteTextAsync(string.Empty);
        await Task.Delay(50, ct);

        // 2. Выделяем текст (если нужно) и копируем
        if (autoSelect)
        {
            // Выделяем всё от начала строки до текущей позиции
            _input.SendSelectToHome();
            await Task.Delay(50, ct);
        }
        
        _input.SendCtrlC();
        
        // 3. Ожидаем появления текста
        string? capturedText = null;
        for (int i = 1; i <= 20; i++)
        {
            await Task.Delay(20, ct);
            var current = await _clip.ReadTextAsync();
            if (current.ok && !string.IsNullOrWhiteSpace(current.text))
            {
                capturedText = current.text;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(capturedText))
        {
            if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
            return;
        }

        // 4. Анализ и конвертация
        var fromLayout = _focus.GetActiveLayout();
        
        // Сравниваем только младшие 4 символа (Language ID), чтобы избежать проблем с полным HKL
        bool isLeftLanguage = fromLayout.EndsWith(_options.LeftCtrlLanguage.Substring(_options.LeftCtrlLanguage.Length - 4), System.StringComparison.OrdinalIgnoreCase);
        var toLayout = isLeftLanguage ? _options.RightCtrlLanguage : _options.LeftCtrlLanguage;

        // 5. Заменяем текст
        bool hasHtml = _clip.IsHtmlFormatAvailable();

        if (autoSelect && hasHtml)
        {
            // РЕЖИМ С ФОРМАТИРОВАНИЕМ (Facebook и др.)
            // Чтобы не испортить ссылки в начале строки, мы не заменяем всю строку,
            // а удаляем только последнее слово и вводим его заново.
            
            // 1. Отменяем выделение всей строки (возвращаем курсор в конец)
            _input.SendRight();
            await Task.Delay(50, ct);

            // 2. Определяем, что именно нужно удалить
            var context = GetLastWordContext(capturedText);
            if (context.HasValue)
            {
                // Удаляем длину всего совпадения (слово + возможный пробел)
                _input.SendBackspace(context.Value.FullMatchLength);
                await Task.Delay(50, ct);

                // Конвертируем только само слово
                string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);
                
                // Печатаем сконвертированное слово и возвращаем пробел
                _input.SendText(converted + context.Value.Suffix);
            }
        }
        else
        {
            // ОБЫЧНЫЙ РЕЖИМ (Блокнот и простые поля) или ручное выделение
            // Используем быстрый метод замены через буфер обмена.
            
            string resultString;
            if (autoSelect)
            {
                var context = GetLastWordContext(capturedText);
                if (!context.HasValue)
                {
                    if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
                    return;
                }

                string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);
                resultString = context.Value.Prefix + converted + context.Value.Suffix;
            }
            else
            {
                resultString = _converter.Convert(capturedText, fromLayout, toLayout);
            }

            await _clip.WriteTextAsync(resultString);
            await Task.Delay(50, ct);
            
            _input.SendCtrlV();
        }

        await Task.Delay(50, ct);

        // 6. Переключаем раскладку клавиатуры
        _focus.SwitchLanguage(toLayout);

        // 7. Восстанавливаем буфер
        if (before.snapshot is not null)
        {
            await _clip.RestoreAsync(before.snapshot);
        }
    }

    private record struct WordContext(string Prefix, string LastWord, string Suffix, int FullMatchLength);

    private static WordContext? GetLastWordContext(string text)
    {
        var lastWordMatch = System.Text.RegularExpressions.Regex.Match(text, @"\S+\s?$");
        if (!lastWordMatch.Success) return null;

        string prefix = text.Substring(0, lastWordMatch.Index);
        string matchValue = lastWordMatch.Value;
        string lastWord = matchValue.TrimEnd(' ');
        string suffix = matchValue.Length > lastWord.Length ? " " : "";

        return new WordContext(prefix, lastWord, suffix, matchValue.Length);
    }
}
