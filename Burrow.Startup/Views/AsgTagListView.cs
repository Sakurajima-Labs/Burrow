using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Views;

public class AsgTagListView : View
{
    private readonly View _rowsContainer;
    private readonly Button _btnAddTag;
    private readonly List<(View Row, TextField KeyField, TextField ValueField)> _rows = new();
    private const int RowStep = 2;

    public AsgTagListView(IReadOnlyDictionary<string, string>? initialTags = null)
    {
        Width = Dim.Fill();
        CanFocus = true;

        var lblTags = new Label
        {
            Text = "ASG Tags (Key / Value):",
            X = 0,
            Y = 0
        };
        

        _rowsContainer = new View
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = 1,
            CanFocus = true
        };

        _btnAddTag = new Button
        {
            Text = "_+ Add Tag",
            X = 0,
            Y = 3,
            ShadowStyle = ShadowStyles.None
        };
        
        

        Add(lblTags, _rowsContainer, _btnAddTag);
        _btnAddTag.Accepted += (_, _) => AddRow(focusNew: true);

        if (initialTags != null && initialTags.Count > 0)
        {
            foreach (var (key, value) in initialTags)
            {
                AddRow(key, value);
            }
        }
        else
        {
            AddRow();
        }
    }

    public Dictionary<string, string> GetTags()
    {
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (_, keyField, valueField) in _rows)
        {
            var key = keyField.Text.Trim();
            var value = valueField.Text.Trim();

            if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(value))
            {
                continue; // Ignore untouched blank rows
            }
            
            tags[key] = value;
        }

        return tags;
    }

    private void AddRow(string key = "", string value = "", bool focusNew = false)
    {
        var row = new View
        {
            X = 0,
            Y = _rows.Count * RowStep,
            Width = Dim.Fill(),
            Height = 1,
            CanFocus = true
        };

        var txtKey = CreateTrimmedTextField(key, 0, 0, Dim.Percent(30));
        var txtValue = CreateTrimmedTextField(value, Pos.Right(txtKey) + 1, 0, Dim.Percent(30));
        var btnRemove = new Button
        {
            Text = "X",
            X = Pos.Right(txtValue) + 1,
            Y = 0,
            ShadowStyle = ShadowStyles.None
        };

        var entry = (Row: row, KeyField: txtKey, ValueField: txtValue);

        btnRemove.Accepted += (_, _) => RemoveRow(entry);

        row.Add(txtKey, txtValue, btnRemove);
        _rowsContainer.Add(row);
        _rows.Add(entry);

        SyncLayout();

        if (focusNew)
        {
            txtKey.SetFocus();
        }
    }

    private void RemoveRow((View Row, TextField KeyField, TextField ValueField) entry)
    {
        if (_rows.Count <= 1)
        {
            entry.KeyField.Text = string.Empty;
            entry.ValueField.Text = string.Empty;
            entry.KeyField.SetFocus();
            return;
        }

        int index = _rows.IndexOf(entry);
        _rows.RemoveAt(index);
        _rowsContainer.Remove(entry.Row);
        entry.Row.Dispose();

        for (int i = 0; i < _rows.Count; i++)
        {
            _rows[i].Row.Y = i * RowStep;
        }

        SyncLayout();

        int focusIndex = Math.Min(index, _rows.Count - 1);
        _rows[focusIndex].KeyField.SetFocus();
    }

    private void SyncLayout()
    {
        int rowsHeight = Math.Max(1, (_rows.Count * RowStep) - 1);

        _rowsContainer.Height = rowsHeight;
        _btnAddTag.Y = rowsHeight + 2;
        Height = rowsHeight + 3;
        
        _rowsContainer.SetNeedsLayout();
        SetNeedsLayout();
        SuperView?.SetNeedsLayout();
        SuperView?.SetNeedsDraw();
    }

    private static TextField CreateTrimmedTextField(string text, Pos x, Pos y, Dim width)
    {
        var tf = new TextField { Text = text, X = x, Y = y, Width = width };
        tf.HasFocusChanged += (_, e) =>
        {
            if (!e.NewValue)
            {
                var trimmed = tf.Text.Trim();
                if (trimmed != tf.Text)
                {
                    tf.Text = trimmed;
                }
            }
        };
        return tf;
    }

}