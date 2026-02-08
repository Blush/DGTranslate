using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Core;

namespace DGTranslate.Services;

public class JsonLanguageService : ILanguageService
{
    private const string FILE_NAME = "languages.json";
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

    public void RemovePair(LanguagePair pair)
    {
        var existing = _pairs.FirstOrDefault(p => p.Source == pair.Source && p.Target == pair.Target);
        if (existing != null && _pairs.Count > 1) // Keep at least one
        {
            _pairs.Remove(existing);
            if (_currentPair == existing)
            {
                _currentPair = _pairs[0];
            }
            Save();
        }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(FILE_NAME))
            {
                var json = File.ReadAllText(FILE_NAME);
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
            File.WriteAllText(FILE_NAME, json);
        }
        catch
        {
            // Fail silently
        }
    }
}
