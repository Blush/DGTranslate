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
            var lastWordMatch = System.Text.RegularExpressions.Regex.Match(capturedText, @"\S+\s?$");
            if (lastWordMatch.Success)
            {
                string matchValue = lastWordMatch.Value;
                string lastWord = matchValue.TrimEnd(' ');
                string suffix = matchValue.Length > lastWord.Length ? " " : "";

                // Удаляем длину всего совпадения (слово + возможный пробел)
                _input.SendBackspace(matchValue.Length);
                await Task.Delay(50, ct);

                // Конвертируем только само слово
                string converted = _converter.Convert(lastWord, fromLayout, toLayout);
                
                // Печатаем сконвертированное слово и возвращаем пробел
                _input.SendText(converted + suffix);
            }
        }
        else
        {
            // ОБЫЧНЫЙ РЕЖИМ (Блокнот и простые поля) или ручное выделение
            // Используем быстрый метод замены через буфер обмена.
            
            string resultString;
            if (autoSelect)
            {
                var lastWordMatch = System.Text.RegularExpressions.Regex.Match(capturedText, @"\S+\s?$");
                if (!lastWordMatch.Success)
                {
                    if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
                    return;
                }

                string prefix = capturedText.Substring(0, lastWordMatch.Index);
                string matchValue = lastWordMatch.Value;
                string lastWord = matchValue.TrimEnd(' ');
                string suffix = matchValue.Length > lastWord.Length ? " " : "";

                string converted = _converter.Convert(lastWord, fromLayout, toLayout);
                resultString = prefix + converted + suffix;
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
}
