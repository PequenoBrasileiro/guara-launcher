namespace Guara;

sealed class AdaptiveGrid : Grid
{
    readonly int wide, narrow;
    readonly double threshold;
    int columns;

    public AdaptiveGrid(int wide, int narrow, double threshold, params FrameworkElement[] items)
    {
        this.wide = wide;
        this.narrow = narrow;
        this.threshold = threshold;
        foreach (var item in items) Children.Add(item);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        int count = constraint.Width < threshold ? narrow : wide;
        if (columns != count) SetColumns(count);
        return base.MeasureOverride(constraint);
    }

    void SetColumns(int count)
    {
        columns = count;
        ColumnDefinitions.Clear();
        RowDefinitions.Clear();
        for (int i = 0; i < count; i++) ColumnDefinitions.Add(new());
        for (int i = 0; i < Children.Count; i++)
        {
            if (i % count == 0) RowDefinitions.Add(new() { Height = GridLength.Auto });
            var child = (FrameworkElement)Children[i];
            child.Margin = new Thickness(0, 0, i % count == count - 1 ? 0 : 10, 10);
            SetColumn(child, i % count);
            SetRow(child, i / count);
        }
    }
}
