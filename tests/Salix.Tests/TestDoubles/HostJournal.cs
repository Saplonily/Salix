namespace Salix.Tests;

/// <summary>
/// Ordered log of host and backend callbacks. Tests assert relative order instead of reading private state,
/// so the log only records entries that carry meaning for the lifecycle contract.
/// </summary>
internal sealed class HostJournal
{
    private readonly List<string> _entries = [];

    public IReadOnlyList<string> Entries => _entries;

    public void Record(string entry) => _entries.Add(entry);

    public int Count(string entry) => _entries.Count(item => item == entry);

    /// <summary>Asserts that every entry was recorded and that their first occurrences appear in the given order.</summary>
    public void AssertOrder(params string[] expected)
    {
        int previous = -1;

        foreach (string entry in expected)
        {
            int index = _entries.IndexOf(entry);
            if (index < 0)
            {
                Assert.Fail($"Journal entry '{entry}' was never recorded. Recorded: {string.Join(", ", _entries)}");
            }

            Assert.IsGreaterThan(previous, index, $"Journal order is wrong, expected '{entry}' after index {previous}. Recorded: {string.Join(", ", _entries)}");
            previous = index;
        }
    }
}
