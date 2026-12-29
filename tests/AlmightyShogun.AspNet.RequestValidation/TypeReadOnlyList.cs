using System.Collections;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Implements only IReadOnlyList<T>, neither an array nor IList, to show that List accepts it.
public sealed class TypeReadOnlyList(params int[] items) : IReadOnlyList<int>
{
    public int Count => items.Length;

    public int this[int index] => items[index];

    public IEnumerator<int> GetEnumerator() => ((IEnumerable<int>)items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
