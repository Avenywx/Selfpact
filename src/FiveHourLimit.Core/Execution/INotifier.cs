// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

namespace FiveHourLimit.Core.Execution;

/// <summary>Shows a Windows notification. Implemented in the UI layer.</summary>
public interface INotifier
{
    void Notify(string title, string message);

    void NotifyReminder(ReminderMessage reminder);
}
