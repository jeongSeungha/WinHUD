namespace WinHud.Core.Online;

/// <summary>화면에 보여줄 일정 하나. 시각은 화면의 시간대로 맞춰져 있다.</summary>
public sealed record AgendaItem(string Title, DateTimeOffset Start, DateTimeOffset End, bool IsAllDay);
