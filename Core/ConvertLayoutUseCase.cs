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

    public async Task RunAsync(CancellationToken ct)
    {
        // Небольшая пауза, чтобы физическое нажатие клавиши Pause/Break было обработано системой
        await Task.Delay(100, ct);

        // Сбрасываем модификаторы, чтобы они не мешали (могли быть нажаты физически)
        _input.SendReleaseModifiers();
        await Task.Delay(50, ct);

        // 1. Определяем текущую раскладку
        string currentLayout = _focus.GetActiveLayout();
        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Current Layout = {currentLayout}");
        
        // Определяем целевую раскладку
        string targetLayout;
        if (currentLayout.EndsWith(_options.LeftCtrlLanguage.Substring(_options.LeftCtrlLanguage.Length - 4)))
        {
            targetLayout = _options.RightCtrlLanguage;
        }
        else
        {
            targetLayout = _options.LeftCtrlLanguage;
        }
        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Target Layout = {targetLayout}");

        // 2. Выделяем текст до предыдущего пробела
        var before = await _clip.ReadTextAsync();
        
        // Вместо очистки буфера будем ждать изменения текста или просто успешного копирования
        // await _clip.WriteTextAsync(""); // Убираем очистку
        await Task.Delay(50, ct);

        _input.SendSelectWord();
        await Task.Delay(250, ct); 
        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Sent SelectWord (Ctrl+Shift+Left)");
        
        // Копируем выделенное
        _input.SendCtrlC();
        string? capturedText = null;
        for (int i = 1; i <= 40; i++) 
        {
            await Task.Delay(25, ct);
            var current = await _clip.ReadTextAsync();
            
            // Если текст в буфере изменился относительно того что было ДО или он просто не пустой (если до этого был пустой)
            if (current.ok && !string.IsNullOrEmpty(current.text) && current.text != (before.text ?? ""))
            {
                capturedText = current.text;
                break;
            }
        }

        // Если текст не изменился, но он не пустой, возможно мы выделили то же самое слово, которое уже было в буфере
        if (capturedText == null)
        {
            var finalCheck = await _clip.ReadTextAsync();
            if (finalCheck.ok && !string.IsNullOrEmpty(finalCheck.text))
            {
                capturedText = finalCheck.text;
            }
        }

        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Captured Text = '{capturedText}'");

        if (string.IsNullOrEmpty(capturedText)) 
        {
            System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: No text captured, aborting.");
            // Восстанавливаем буфер
            if (before.snapshot != null) await _clip.RestoreAsync(before.snapshot);
            return;
        }

        // 3. Переводим текст
        string convertedText = _converter.Convert(capturedText, currentLayout, targetLayout);
        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Converted Text = '{convertedText}'");
        
        if (convertedText == capturedText) 
        {
            System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Text already matches target layout, aborting.");
            if (before.snapshot != null) await _clip.RestoreAsync(before.snapshot);
            return;
        }

        // 4. Заменяем
        System.Console.WriteLine($"[DEBUG_LOG] ConvertLayout: Replacing text via Clipboard (Ctrl+V)");
        
        // Записываем результат в буфер
        await _clip.WriteTextAsync(convertedText);
        await Task.Delay(20, ct);
        
        // Вставляем (Ctrl+V заменяет выделение)
        _input.SendCtrlV();
        
        // Даем время на вставку перед восстановлением буфера
        await Task.Delay(100, ct);

        // Восстанавливаем буфер
        if (before.snapshot != null)
        {
            await _clip.RestoreAsync(before.snapshot);
        }
    }
}
