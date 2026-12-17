using WinHud.Core.Settings;

namespace WinHud.App.Settings;

/// <summary>
/// 지금 쓰고 있는 설정과, 설정 파일을 해석하지 못했는지. Unreadable이면 오버레이에 경고 한 줄이 뜬다.
/// 값으로 비교되므로, 다시 읽은 결과가 앞의 것과 같으면 바뀐 것이 없는 것이다(05 문서 4절).
/// </summary>
internal sealed record SettingsState(HudSettings Settings, bool Unreadable)
{
    /// <summary>앱이 뜰 때. 파일을 해석할 수 없으면 전부 기본값이고 경고가 켜진다(개요 7절).</summary>
    public static SettingsState AtStartup(SettingsLoadResult loaded) => new(loaded.Settings, loaded.FileUnreadable);

    /// <summary>
    /// 도는 중에 파일을 다시 읽었을 때. 해석할 수 없으면 쓰던 설정을 그대로 쓰고 경고만 켠다.
    /// 편집하는 도중의 저장 때문에 화면이 기본값으로 튀지 않게 한다.
    /// </summary>
    public SettingsState Reloaded(SettingsLoadResult loaded) =>
        loaded.FileUnreadable ? this with { Unreadable = true } : new SettingsState(loaded.Settings, false);
}
