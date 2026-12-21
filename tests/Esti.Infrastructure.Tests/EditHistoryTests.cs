using Esti.Application;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class EditHistoryTests
{
    [Fact]
    public void UndoReturnsTheReplacedStateAndRedoReturnsTheOneItLeft()
    {
        var history = new EditHistory<string>();
        history.Sync(1);
        history.Record("a", 2);
        history.Record("b", 3);

        Assert.Equal("b", history.PeekUndo());
        history.CommitUndo("c", 4);
        Assert.Equal("a", history.PeekUndo());
        Assert.Equal("c", history.PeekRedo());
        history.CommitRedo("b", 5);
        Assert.Equal("b", history.PeekUndo());
        Assert.False(history.CanRedo);
        Assert.Equal(5, history.Version);
    }

    [Fact]
    public void ANewSaveClearsRedo()
    {
        var history = new EditHistory<string>();
        history.Record("a", 2);
        history.CommitUndo("b", 3);
        Assert.True(history.CanRedo);

        history.Record("b", 4);

        Assert.False(history.CanRedo);
    }

    [Fact]
    public void AnUnknownStoredVersionDiscardsTheHistory()
    {
        var history = new EditHistory<string>();
        history.Sync(1);
        history.Record("a", 2);

        Assert.False(history.Sync(2));
        Assert.True(history.CanUndo);
        Assert.True(history.Sync(7));
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void HistoryIsBoundedAndEmptyReplaysAreRejected()
    {
        var history = new EditHistory<int>(2);
        for (var number = 0; number < 5; number++) history.Record(number, number + 1);

        Assert.Equal(4, history.PeekUndo());
        history.CommitUndo(5, 10);
        history.CommitUndo(4, 11);
        Assert.False(history.CanUndo);
        Assert.Throws<InvalidOperationException>(() => history.PeekUndo());
        Assert.Throws<InvalidOperationException>(() => history.CommitUndo(0, 12));
        Assert.Throws<InvalidOperationException>(() => new EditHistory<int>().PeekRedo());
        Assert.Throws<ArgumentOutOfRangeException>(() => new EditHistory<int>(0));
    }
}
