// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Services;

public sealed class RuleSet
{
    public List<Rule> Rules { get; set; } = [];
}

/// <summary>Rules (JSON file) and their exemptions (SQLite). Every mutation is saved before it is announced.</summary>
public sealed class LimitStore
{
    private readonly JsonFileStore<RuleSet> _file;
    private readonly UsageDatabase _database;
    private readonly Lock _gate = new();
    private readonly List<Rule> _rules = [];
    private readonly List<Exemption> _exemptions = [];

    public LimitStore(UsageDatabase database, string? rulesPath = null)
    {
        _database = database;
        _file = new JsonFileStore<RuleSet>(rulesPath ?? AppPaths.RulesFile);
    }

    public event EventHandler? Changed;

    public void Load()
    {
        lock (_gate)
        {
            _rules.Clear();
            _rules.AddRange(_file.Load().Rules);
            _exemptions.Clear();
            _exemptions.AddRange(_database.LoadExemptions());
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<Rule> GetRules()
    {
        lock (_gate)
        {
            return _rules.ToList();
        }
    }

    public IReadOnlyList<Exemption> GetExemptions()
    {
        lock (_gate)
        {
            return _exemptions.ToList();
        }
    }

    public bool IsPaused(Guid ruleId)
    {
        lock (_gate)
        {
            return _rules.Any(r => r.Id == ruleId) && IsPausedCore(ruleId);
        }
    }

    public void AddRule(Rule rule) => Change(() => _rules.Add(rule));

    public void UpdateRule(Rule rule) => Change(() =>
    {
        var index = _rules.FindIndex(r => r.Id == rule.Id);
        if (index >= 0)
        {
            rule.UsageResetAt = _rules[index].UsageResetAt;
            _rules[index] = rule;
        }
    });

    public void ResetUsage(Guid ruleId, DateTimeOffset now) => Change(() =>
    {
        if (_rules.Find(rule => rule.Id == ruleId) is { } rule)
        {
            rule.UsageResetAt = now;
        }
    });

    public void DeleteRule(Guid ruleId) => Change(() =>
    {
        _rules.RemoveAll(r => r.Id == ruleId);
        _database.DeleteExemptionsForRule(ruleId);
        _exemptions.RemoveAll(e => e.RuleId == ruleId);
    });

    public void Pause(Guid ruleId, DateTimeOffset now) => Change(() =>
    {
        if (IsPausedCore(ruleId))
        {
            return;
        }

        var pause = new Exemption { Kind = ExemptionKind.Pause, RuleId = ruleId, Start = now };
        pause.Id = _database.InsertExemption(pause);
        _exemptions.Add(pause);
    });

    public void Resume(Guid ruleId, DateTimeOffset now) => Change(() =>
    {
        foreach (var pause in _exemptions.Where(e => e.Kind == ExemptionKind.Pause && e.RuleId == ruleId && e.End is null))
        {
            pause.End = now;
            _database.UpdateExemptionEnd(pause.Id, now);
        }
    });

    public void GrantDelay(string exeName, DateTimeOffset now, TimeSpan duration) => Change(() =>
    {
        var delay = new Exemption
        {
            Kind = ExemptionKind.Delay,
            Exe = exeName,
            Start = now,
            End = now + duration
        };
        delay.Id = _database.InsertExemption(delay);
        _exemptions.Add(delay);
    });

    private bool IsPausedCore(Guid ruleId) =>
        _exemptions.Any(e => e.Kind == ExemptionKind.Pause && e.RuleId == ruleId && e.End is null);

    private void Change(Action mutation)
    {
        lock (_gate)
        {
            mutation();
            _file.Save(new RuleSet { Rules = _rules });
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
