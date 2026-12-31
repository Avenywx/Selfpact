// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Protection;

namespace FiveHourLimit.App.ViewModels;

/// <summary>
/// The gate in front of a protected operation: asks for the password, or for a reason to send to the AI,
/// or only for the length of a delay when nothing protects it.
/// </summary>
public sealed partial class ProtectionDialogViewModel : ObservableObject
{
    private readonly ProtectionService _protection;

    public ProtectionDialogViewModel(
        ProtectionService protection,
        ProtectedAction action,
        string description,
        bool asksForMinutes,
        bool passwordOnly = false)
    {
        _protection = protection;
        Action = action;
        Description = description;
        AsksForMinutes = asksForMinutes;

        var level = passwordOnly ? ProtectionLevel.Password : protection.GetLevel(action);
        NeedsPassword = level == ProtectionLevel.Password;
        NeedsReason = level == ProtectionLevel.AiReview;

        var maximum = protection.MaxDelayMinutes;
        MinuteOptions = new[] { 5, 10, 15, 20, 30, 45, 60 }
            .Where(minutes => minutes <= maximum)
            .Append(maximum)
            .Distinct()
            .Order()
            .ToList();
        _minutes = MinuteOptions.Contains(10) ? 10 : maximum;
    }

    public ProtectedAction Action { get; }

    public string Description { get; }

    public bool NeedsPassword { get; }

    public bool NeedsReason { get; }

    public bool AsksForMinutes { get; }

    public bool ShowsMinutes => AsksForMinutes && !NeedsReason;

    public IReadOnlyList<int> MinuteOptions { get; }

    public string Title => Loc.Get(NeedsPassword ? "Protection.PasswordTitle" : NeedsReason ? "Protection.AiTitle" : "Delay.ChooseTitle");

    public string SubmitText => Loc.Get(NeedsReason ? "Protection.Submit" : "Common.Ok");

    public ProtectionOutcome? Outcome { get; private set; }

    public string? EnteredPassword { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    private string _password = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    private string _reason = "";

    [ObservableProperty]
    private int _minutes;

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    public bool IsIdle => !IsBusy;

    public bool CanSubmit =>
        !IsBusy
        && (!NeedsPassword || Password.Trim().Length > 0)
        && (!NeedsReason || Reason.Trim().Length > 0);

    /// <summary>Returns true when the operation may go ahead; otherwise the reason is in <see cref="Message"/>.</summary>
    public async Task<bool> SubmitAsync()
    {
        IsBusy = true;
        Message = "";
        try
        {
            if (NeedsPassword)
            {
                if (!_protection.VerifyPassword(Password))
                {
                    Message = Loc.Get("Protection.WrongPassword");
                    return false;
                }

                EnteredPassword = Password.Trim();
                Outcome = ProtectionOutcome.Allow(AsksForMinutes ? Minutes : 0);
                return true;
            }

            if (NeedsReason)
            {
                var outcome = await _protection.ReviewWithAiAsync(Action, Description, Reason.Trim(), CancellationToken.None);
                if (!outcome.Granted)
                {
                    Message = outcome.Message ?? Loc.Get("Protection.Denied");
                    return false;
                }

                Outcome = outcome;
                return true;
            }

            Outcome = ProtectionOutcome.Allow(AsksForMinutes ? Minutes : 0);
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
