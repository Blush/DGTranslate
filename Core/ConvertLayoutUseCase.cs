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

        // 2. Выделяем слово (если нужно) и копируем
        if (autoSelect)
        {
            _input.SendSelectWord();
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

        // 4. Конвертируем
        var fromLayout = _focus.GetActiveLayout();
        
        // Сравниваем только младшие 4 символа (Language ID), чтобы избежать проблем с полным HKL
        bool isLeftLanguage = fromLayout.EndsWith(_options.LeftCtrlLanguage.Substring(_options.LeftCtrlLanguage.Length - 4), System.StringComparison.OrdinalIgnoreCase);
        var toLayout = isLeftLanguage ? _options.RightCtrlLanguage : _options.LeftCtrlLanguage;
        
        var converted = _converter.Convert(capturedText, fromLayout, toLayout);

        // 5. Заменяем текст
        await _clip.WriteTextAsync(converted);
        await Task.Delay(50, ct);
        
        _input.SendBackspace(); // Удалить выделенное оригинальное слово
        await Task.Delay(20, ct);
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
