using System.Collections;

namespace WinHud.Core.Display;

/// <summary>
/// 내용으로 비교하는 목록. 레코드는 목록을 참조로 비교하는데, 화면이 같은지는 내용으로 봐야 한다.
/// 전체 화면에 쓸 값(FullscreenView)의 목록은 모두 이것이다.
/// </summary>
public sealed class ViewList<T> : IReadOnlyList<T>, IEquatable<ViewList<T>>
{
    private readonly T[] _items;

    public ViewList(IEnumerable<T> items) => _items = items.ToArray();

    public static ViewList<T> Empty { get; } = new(Array.Empty<T>());

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    public bool Equals(ViewList<T>? other) => other is not null && Enumerable.SequenceEqual(_items, other._items);

    public override bool Equals(object? obj) => Equals(obj as ViewList<T>);

    public override int GetHashCode() => _items.Length;

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}

/// <summary>ViewList를 짧게 만드는 도우미.</summary>
public static class ViewList
{
    public static ViewList<T> Of<T>(params T[] items) => new(items);
}
