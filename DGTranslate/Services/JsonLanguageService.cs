using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Core;

namespace DGTranslate.Services;

public class JsonLanguageService : ILanguageService
{
    private const string FileName = "languages.json";
    private readonly List<LanguagePair> _pairs = new();
    private LanguagePair _currentPair;

    public JsonLanguageService()
    {
        Load();
        if (_pairs.Count == 0)
        {
            _pairs.Add(new LanguagePair("auto", "RU"));
            Save();
        }
        _currentPair = _pairs[0];
    }

    public IReadOnlyList<LanguagePair> GetPairs() => _pairs;

    public LanguagePair GetCurrentPair() => _currentPair;

    public void SetCurrentPair(LanguagePair pair)
    {
        _currentPair = pair;
    }

    public void AddPair(LanguagePair pair)
    {
        if (!_pairs.Any(p => p.Source == pair.Source && p.Target == pair.Target))
        {
            _pairs.Add(pair);
            Save();
        }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(FileName))
            {
                var json = File.ReadAllText(FileName);
                var loaded = JsonSerializer.Deserialize<List<LanguagePair>>(json);
                if (loaded != null)
                {
                    _pairs.Clear();
                    _pairs.AddRange(loaded);
                }
            }
        }
        catch
        {
            // Fail silently or use defaults
        }
    }

    private void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_pairs, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FileName, json);
        }
        catch
        {
            // Fail silently
        }
    }
}
