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

        string resultString;
        if (autoSelect)
        {
            // Ищем последнее слово в захваченной строке (включая спецсимволы)
            // Слово - это последовательность непробельных символов, 
            // за которой может следовать ОДИН пробел в конце строки
            var lastWordMatch = System.Text.RegularExpressions.Regex.Match(capturedText, @"\S+\s?$");
            if (!lastWordMatch.Success)
            {
                if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
                return;
            }

            string prefix = capturedText.Substring(0, lastWordMatch.Index);
            string matchValue = lastWordMatch.Value;
            
            // Если в конце есть пробел, отделяем его, чтобы не конвертировать
            string lastWord = matchValue.TrimEnd(' ');
            string suffix = matchValue.Length > lastWord.Length ? " " : "";

            string converted = _converter.Convert(lastWord, fromLayout, toLayout);
            
            resultString = prefix + converted + suffix;
        }
        else
        {
            // Для ручного выделения конвертируем весь захваченный фрагмент
            resultString = _converter.Convert(capturedText, fromLayout, toLayout);
        }

        // 5. Заменяем текст
        // Так как текст от начала строки до курсора всё еще выделен (или выделен вручную),
        // вставка новой версии строки просто заменит старую.
        await _clip.WriteTextAsync(resultString);
        await Task.Delay(50, ct);
        
        _input.SendCtrlV();
        await Task.Delay(50, ct);

        // 6. Переключаем раскладку клавиатуры
        _focus.SwitchLanguage(toLayout);

        // 7. Восстанавливаем буфер
        if (before.snapshot is not null)
        {
            await _clip.RestoreAsync(before.snapshot);
        }
    }
}
