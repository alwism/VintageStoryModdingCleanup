namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Sort choice of a table. Click on a new column = ascending, click again = descending, third click = back to
///     the default order of the table (Column -1).
/// </summary>
public sealed class SortState {
    public int Column = -1;
    public bool Descending;

    /// <summary>Server column to send: the explicit one or the table's default.</summary>
    public int ServerColumn(int defaultColumn) => Column < 0 ? defaultColumn : Column;

    public void Click(int column) {
        if (Column != column) {
            Column = column;
            Descending = false;
        } else if (!Descending) {
            Descending = true;
        } else {
            Column = -1;
            Descending = false;
        }
    }
}
