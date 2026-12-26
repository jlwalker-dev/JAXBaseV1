/* ------------------------------------------------------------------------------------------------*
 * GridClass 2026-03- 08
 * 
 * I started testing on 3/1 and for the first 6 days I could not get the grid to display.
 * Finally got it to show and sometimes, even though co-pilot and grok both say it's
 * legal and correct, the form fails to render and shows up as a very wide form
 * with a black background and nothing appears.
 * 
 * Three more days later and I'm still not showing data and I know the problem.  
 * When the recordsourcetype is set, that's when data is attached to the grid.
 * However, at that time, the columns don't have the correct bindings (they're null).
 * I fear I've got something fundamentally wrong in the way I'm creating the columns
 * and binding them to the data source.
 * 
 * 
 * 2026-07-14 - JLW
 *      Have sucessfully created the ROBrowser class with a readonly grid.  I'm going
 *      to take what I've learned and apply those lessons here.  I'm wiping out what 
 *      I've got and starting fresh.
 * 
 *      Phase 1 will once again be a read-only grid that fills everything into a simple 
 *      data table.  Record source will be table based.  - COMPLETED
 * 
 *      Phase 2 will be tying in arrays with different data types in a read-only grid. - COMPLETED - 2026-10-25
 * 
 *      Phase 3 will be allowing updates to the grid but not to the underlying data structure. - COMPLETED - 2026-10-30
 * 
 *      Phase 4 will be updating the underlying data table - COMPLETED - 2026-11-02
 *      
 *      Phase 5 will be using an array  - COMPLETED - 2026-11-05
 *      
 *      Phase 6 will use different data types in column 2 of an array and update it
 *      
 * 2026-11-09 - JLW
 *      Tested out the array updates.  Fixed edit/navigation issues so it acts more like VFP.
 *      
 * 2026-11-11 - JLW
 *      Remember the Vets.  Added readonly support for column and grid.
 *      
 * ------------------------------------------------------------------------------------------------*/
using Avalonia.Styling;
using JAXBase.Core;
using JAXBase.Data;
using JAXBase.UI.Dialogs;
using JAXBase.Utilities;
using System.Data;

namespace JAXBase.XBase
{
    public class XBase_Class_Visual_Grid : XBase_Class_Avalonia
    {
        public new string MyBaseClass { get; } = "Grid";
        public new string MyDefaultName { get; } = "grid";

        // Table for grid
        private DataTable? _jaxTable;
        private List<int> _rowRef = [];

        // Original datasession and work area
        int currentDS = 0;
        int currentWA = 0;

        // Current work area
        int thisWA = 0;
        JAXDirectDBF.DBFInfo? thisDBF = null;
        JAXDirectDBF? thisWorkArea = null;


        // Array Record Source
        JAXObjects.Token? arrayRS = null;


        // Grid's current information
        bool GridCellInEdit = false;
        int GridCurrentRow = -1;
        int GridCurrentColumn = -1;

        // Which rows are visible?  TODO - GOOD START!
        private readonly HashSet<Avalonia.Controls.DataGridRow> _visibleRows = new();


        // Define grid reference
        public Avalonia.Controls.DataGrid grid => (Avalonia.Controls.DataGrid)me.avaloniaObject!;

        bool doPostInitSetup = true;

        public XBase_Class_Visual_Grid(JAXObjectWrapper jow, string name) : base(jow, name)
        {
            currentDS = Program.CurrentApp.CurrentDataSession;
            currentWA = Program.CurrentApp.CurrentDS.CurrentWorkArea();
            thisWA = 0;

            AppIO.DebugLog("---- Initializing grid", false);
            SetVisualObject(new Avalonia.Controls.DataGrid(), "Grid", "grid", true, UserObject.URW);
        }


        /* ------------------------------------------------------------------------------------------*
         * PostInit is called after the object has been created and all properties have been set
         * ------------------------------------------------------------------------------------------*/
        public override async Task<bool> PostInit(JAXObjectWrapper? callBack, List<ParameterClass> parameterList)
        {
            // Make dropping possible
            grid.Background = Avalonia.Media.Brushes.Transparent;

            // Process named parameters
            foreach (var param in parameterList)
            {
                if (UserProperties.ContainsKey(param.PName.ToLower()))
                {
                    object? propValue = AppHelper.GetParameterValue(param);

                    if (propValue is not null)
                        await SetProperty(param.PName, propValue, 0);
                }
            }

            // ----------------------------------------
            // Set up events
            // ----------------------------------------
            if (doPostInitSetup)
                SetGridEvents();

            bool result = await base.PostInit(callBack, parameterList);
            return result;
        }

        /* ------------------------------------------------------------------------------------------------*
         * Add a new row to the grid and underlying table.  This is a VFP-style append of a blank row.
         * ------------------------------------------------------------------------------------------------*/
        private async Task AddNewRowAsync()
        {
            if (thisWorkArea is null || _jaxTable is null || grid.ItemsSource is not System.Collections.ObjectModel.ObservableCollection<SimpleDataRow> rowList)
            {
                Toast.Show("No record source bound");
                return;
            }

            if (!UserProperties["allowaddnew"].AsBool())
            {
                Toast.Show("Adding new records is not allowed");
                return;
            }

            // End any in-progress edit
            try
            {
                grid.CommitEdit(Avalonia.Controls.DataGridEditingUnit.Cell, true);
                grid.CommitEdit(Avalonia.Controls.DataGridEditingUnit.Row, true);
            }
            catch { /* ignore if not editing */ }

            // Create blank DataRow with type-appropriate defaults
            var newDataRow = _jaxTable.NewRow();
            foreach (System.Data.DataColumn col in _jaxTable.Columns)
            {
                if (col.DataType == typeof(string))
                    newDataRow[col] = string.Empty;
                else if (col.DataType == typeof(bool))
                    newDataRow[col] = false;
                else if (col.DataType == typeof(DateTime) || col.DataType == typeof(DateOnly))
                    newDataRow[col] = DBNull.Value;
                else if (col.DataType.IsValueType)
                    newDataRow[col] = Activator.CreateInstance(col.DataType) ?? DBNull.Value;
                else
                    newDataRow[col] = DBNull.Value;
            }
            _jaxTable.Rows.Add(newDataRow);
            _rowRef.Add(0);

            var simpleRow = new SimpleDataRow
            {
                RowNumber = rowList.Count + 1,
                Deleted = false
            };
            foreach (System.Data.DataColumn col in _jaxTable.Columns)
                simpleRow.Values[col.ColumnName] = newDataRow[col] ?? DBNull.Value;

            rowList.Add(simpleRow);

            // TODO Phase 4: append a real blank record to the DBF/work area here
            // so later CellEditEnding writes hit the new record instead of the previous CurrentRow.
            await thisWorkArea.DBFAppendRecord(null);

            grid.CurrentColumn = grid.Columns[1];
            grid.ScrollIntoView(simpleRow, grid.Columns[1]);

            await Task.Delay(1);
            if (grid.CurrentColumn is Avalonia.Controls.DataGridBoundColumn boundCol && !boundCol.IsReadOnly)
                grid.BeginEdit();

            AppIO.DebugLog($"Added new row");
            UpdateCurrentMarker();
        }

        /* ------------------------------------------------------------------------------------------------*
         * Puts the ">" marker on the currently selected row and clears it from all others.
         * ------------------------------------------------------------------------------------------------*/
        private void UpdateCurrentMarker()
        {
            if (UserProperties["recordmark"].AsBool() == false || grid.ItemsSource is not System.Collections.ObjectModel.ObservableCollection<SimpleDataRow> rows)
                return;

            for (int i = 0; i < rows.Count; i++)
                rows[i].IsCurrent = (i == grid.SelectedIndex);
        }


        /* ------------------------------------------------------------------------------------------------*
         * Handle key presses for navigation, editing, and adding new rows.
         * ------------------------------------------------------------------------------------------------*/
        private async void Grid_KeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
        {
            AppIO.DebugLog($"---- Grid_KeyDown: Key={e.Key}, Modifiers={e.KeyModifiers}, Handled={e.Handled}");

            // Ctrl+Y (accept either Key.Y or the physical key)
            if ((e.Key == Avalonia.Input.Key.Y || e.PhysicalKey == Avalonia.Input.PhysicalKey.Y)
                && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control))
            {
                e.Handled = true;
                await AddNewRowAsync();
                return;
            }

            if (grid.CurrentColumn is null || grid.SelectedIndex < 0)
                return;

            int colIndex = grid.Columns.IndexOf(grid.CurrentColumn);
            int rowIndex = grid.SelectedIndex;

            // Skip the marker column (index 0)
            const int firstDataCol = 1;
            int lastDataCol = grid.Columns.Count - 1;

            int rowCount = (grid.ItemsSource as System.Collections.ICollection)?.Count ?? 0;

            // If editing, end the edit on Up, Down, Enter, or Shift+Tab so navigation can occur
            bool endEditAndNavigate = GridCellInEdit &&
                (e.Key == Avalonia.Input.Key.Up ||
                 e.Key == Avalonia.Input.Key.Down ||
                 e.Key == Avalonia.Input.Key.Enter ||
                 (e.Key == Avalonia.Input.Key.Tab && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift)));

            if (endEditAndNavigate)
            {
                try
                {
                    grid.CommitEdit(Avalonia.Controls.DataGridEditingUnit.Cell, true);
                    grid.CommitEdit(Avalonia.Controls.DataGridEditingUnit.Row, true);
                }
                catch
                { /* ignore if not editing */
                }

                GridCellInEdit = false;
                AppIO.DebugLog("---- Grid_KeyDown: ended edit for navigation");
                // Do not return; fall through so the navigation below runs
            }

            // Right arrow (when not editing) moves right and wraps like Tab/Enter
            if (!GridCellInEdit && e.Key == Avalonia.Input.Key.Right)
            {
                e.Handled = true;

                if (colIndex < lastDataCol)
                {
                    grid.CurrentColumn = grid.Columns[colIndex + 1];
                    grid.ScrollIntoView(grid.SelectedItem, grid.CurrentColumn);
                }
                else
                {
                    // wrap to next row, first data column
                    grid.CurrentColumn = grid.Columns[firstDataCol];
                    grid.ScrollIntoView(grid.SelectedItem, grid.Columns[firstDataCol]);
                }

                return;
            }

            if (e.Key == Avalonia.Input.Key.Tab)
            {
                e.Handled = true;

                if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift))
                {
                    // Shift+Tab → move left
                    if (colIndex > firstDataCol)
                        grid.CurrentColumn = grid.Columns[colIndex - 1];
                    else
                        grid.CurrentColumn = grid.Columns[lastDataCol];
                }
                else
                {
                    // Tab → move right
                    if (colIndex < lastDataCol)
                        grid.CurrentColumn = grid.Columns[colIndex + 1];
                    else
                    {
                        // wrap to next row, first data column
                        grid.CurrentColumn = grid.Columns[firstDataCol];
                        grid.ScrollIntoView(grid.SelectedItem, grid.Columns[firstDataCol]);
                    }
                }
                return;
            }

            // ENTER KEY handling: move right (like Tab) and wrap to next row first column
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;

                if (colIndex < lastDataCol)
                {
                    grid.CurrentColumn = grid.Columns[colIndex + 1];
                    grid.ScrollIntoView(grid.SelectedItem, grid.CurrentColumn);
                }
                else
                {
                    // wrap to next row, first data column
                    grid.CurrentColumn = grid.Columns[firstDataCol];
                    grid.ScrollIntoView(grid.SelectedItem, grid.Columns[firstDataCol]);
                }

                return;
            }

            // Up / Down navigation (also used after ending an edit)
            if (e.Key == Avalonia.Input.Key.Up)
            {
                e.Handled = true;
                if (rowIndex > 0)
                    grid.SelectedIndex = rowIndex - 1;
                return;
            }

            if (e.Key == Avalonia.Input.Key.Down)
            {
                e.Handled = true;
                if (rowIndex < rowCount - 1)
                    grid.SelectedIndex = rowIndex + 1;
                return;
            }

            // Start edit when the user begins typing (printable character; Shift allowed for uppercase)
            if (!GridCellInEdit
                && !e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control)
                && !e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Alt)
                && grid.CurrentColumn is Avalonia.Controls.DataGridBoundColumn boundCol
                && boundCol.IsReadOnly == false
                && IsPrintableKey(e.Key))
            {
                e.Handled = true;
                grid.BeginEdit();
                return;
            }
        }

        /* ------------------------------------------------------------------------------------------------*
         * Determines if a key is a printable character (letters, digits, punctuation, space, etc.).
         * ------------------------------------------------------------------------------------------------*/
        private static bool IsPrintableKey(Avalonia.Input.Key key)
        {
            // Letters, digits, punctuation, space, etc. Adjust the range if you need more keys.
            return key >= Avalonia.Input.Key.A && key <= Avalonia.Input.Key.Z
                || key >= Avalonia.Input.Key.D0 && key <= Avalonia.Input.Key.D9
                || key >= Avalonia.Input.Key.NumPad0 && key <= Avalonia.Input.Key.NumPad9
                || key == Avalonia.Input.Key.Space
                || key == Avalonia.Input.Key.OemMinus
                || key == Avalonia.Input.Key.OemPlus
                || key == Avalonia.Input.Key.OemPeriod
                || key == Avalonia.Input.Key.OemComma
                || key == Avalonia.Input.Key.OemQuestion
                || key == Avalonia.Input.Key.OemTilde
                || key == Avalonia.Input.Key.OemOpenBrackets
                || key == Avalonia.Input.Key.OemCloseBrackets
                || key == Avalonia.Input.Key.OemPipe
                || key == Avalonia.Input.Key.OemQuotes
                || key == Avalonia.Input.Key.OemSemicolon
                || key == Avalonia.Input.Key.OemBackslash;
        }


        /* ------------------------------------------------------------------------------------------------*
         * Fires when a cell is about to exit edit mode. This is the event that allows you to validate
         * the new value and cancel the edit if necessary.
         * ------------------------------------------------------------------------------------------------*/
        private async void Grid_CellEditEnding(object? sender, Avalonia.Controls.DataGridCellEditEndingEventArgs e)
        {
            AppIO.DebugLog("---- ---- Grid_CellEditEnding");

            if (e.EditAction != Avalonia.Controls.DataGridEditAction.Commit)
                return;

            int colIdx = grid.Columns.IndexOf(e.Column);
            int rowIdx = e.Row != null ? e.Row.Index : -1;

            if (colIdx < 0 || rowIdx < 0) return;

            // ------------------------------------------------------------------
            // Prefer the value the user actually typed / chose
            // ------------------------------------------------------------------
            object? value = null;

            if (e.EditingElement is Avalonia.Controls.TextBox tb)
                value = tb.Text;
            else if (e.EditingElement is Avalonia.Controls.CheckBox cb)
                value = cb.IsChecked;
            // Add other editor types here as you introduce them (ComboBox, etc.)

            // Fallback only if we couldn't read the editor
            if (value is null)
                value = await Grid_GetCurrentCellValue(colIdx);

            if (value is null)
            {
                Toast.Show("Invalid Entry");
                e.Cancel = true;
                return;
            }

            // ------------------------------------------------------------------
            // Find the matching XBase column (same logic as before)
            // ------------------------------------------------------------------
            JAXObjects.Token colCount = await me.GetProperty("columncount");

            JAXObjectWrapper? col = null;
            JAXObjects.Token? colNum = new(-1);

            for (int i = 0; i < colCount.AsInt(); i++)
            {
                col = await me.GetObject(i);

                if (col is not null)
                {
                    colNum = await col.GetProperty("columnnumber");
                    if (colNum.AsInt() == colIdx - 1)
                        break;
                }
            }

            if (col is null)
            {
                AppIO.DebugLog($"Could not find column {colIdx}");
                Toast.Show($"Could not find column {colIdx}");
                return;
            }

            // ------------------------------------------------------------------
            // Convert / validate the value
            // ------------------------------------------------------------------
            JAXObjects.Token tk = new(value);
            string strValue = tk.AsString();

            string type = "";

            if (thisWorkArea is not null)
                type = thisDBF!.Fields[colNum.AsInt()].FieldType;
            else if (arrayRS is not null)
            {
                if (rowIdx + 1 > arrayRS.Row || colIdx + 1 > arrayRS.Col)
                {
                    Toast.Show($"Invalid array dimension {rowIdx + 1},{colIdx + 1}");
                    e.Cancel = true;
                    return;
                }
                arrayRS.SetElement(rowIdx + 1, colIdx + 1);
                type = arrayRS.Element.Type;

                // Logical array cells accept T/F in the editor
                if (type == "L")
                {
                    string s = strValue.Trim().TrimStart('.').TrimEnd('.').ToUpperInvariant();
                    if (s == "T" || s == "TRUE" || s == "Y" || s == "1")
                        strValue = ".T.";
                    else if (s == "F" || s == "FALSE" || s == "N" || s == "0")
                        strValue = ".F.";
                }
            }
            else
            {
                // TODO - Error
                Toast.Show("No record source available");
                e.Cancel = true;
                return;
            }

            if (!JAXLib.CheckStringValueType(strValue, type))
            {
                Toast.Show("Invalid Entry");
                e.Cancel = true;
                return;
            }

            // Convert to the proper CLR type
            switch (type)
            {
                case "B":
                case "F":
                case "I":
                case "N":
                case "Y":
                    if (double.TryParse(strValue, out double d))
                        value = d;
                    else
                    {
                        Toast.Show("Invalid Entry");
                        e.Cancel = true;
                        return;
                    }
                    break;

                case "D":
                    value = DateOnly.FromDateTime(JAXLib.CtoT(strValue));
                    break;

                case "T":
                    value = JAXLib.CtoT(strValue);
                    break;

                default:
                    value = strValue;
                    break;
            }

            // ------------------------------------------------------------------
            // Call the column/grid valid method before committing
            // ------------------------------------------------------------------
            // After value conversion, before writing to the record source
            if (col is not null)
            {
                JAXObjectWrapper colObj = (JAXObjectWrapper)UserProperties["objects"]._avalue[GridCurrentColumn - 1].Value;
                await colObj.MethodCall("valid");   // column's textbox Valid

                if (Program.CurrentApp.ReturnValue.Element.Value is false)
                {
                    AppIO.DebugLog("---- column Valid returned false – staying in edit");
                    e.Cancel = true;
                    return;
                }
            }

            Program.CurrentApp.ParameterClassList.Clear();
            AppHelper.LoadTokenValToParameters(new(rowIdx + 1));   // nRow
            AppHelper.LoadTokenValToParameters(new(colIdx + 1));   // nCol (adjust if your valid expects 1-based data column)
            AppHelper.LoadTokenValToParameters(new(value));        // uValue

            // Call Grid Valid
            await _CallMethod("valid");

            if (Program.CurrentApp.ReturnValue.Element.Value is false)
            {
                AppIO.DebugLog("---- Grid_CellEditEnding: valid returned false – staying in edit");
                e.Cancel = true;
                return;
            }

            // ------------------------------------------------------------------
            // Write the value by field name (avoids all marker/visual index issues)
            // ------------------------------------------------------------------
            string fieldName = (await col!.GetProperty("recordsource")).AsString();

            if (thisWorkArea is not null && thisDBF is not null && thisDBF.DBFStream is not null)
            {
                // Table / DBF source
                if (!string.IsNullOrWhiteSpace(fieldName))
                {
                    if (grid.SelectedItem is SimpleDataRow simpleRow)
                    {
                        simpleRow.Values[fieldName] = value ?? DBNull.Value;

                        var current = grid.SelectedItem;
                        grid.SelectedItem = null;
                        grid.SelectedItem = current;
                    }

                    thisDBF.CurrentRow.Rows[0][fieldName] = value;
                    await thisWorkArea.DBFWriteRecord(thisDBF.CurrentRow.Rows[0], false);
                }
                else
                {
                    Toast.Show("Could not determine field name");
                    e.Cancel = true;
                }
            }
            else if (arrayRS is not null)
            {
                // Array source
                if (rowIdx + 1 > arrayRS.Row || colIdx + 1 > arrayRS.Col)
                {
                    Toast.Show($"Invalid array dimension {rowIdx + 1},{colIdx + 1}");
                    e.Cancel = true;
                }
                else
                {
                    arrayRS.SetElement(rowIdx + 1, colIdx + 1);

                    if (type == "L")
                    {
                        string s = strValue.Trim().TrimStart('.').TrimEnd('.').ToUpperInvariant();
                        if (s == "T" || s == "TRUE" || s == "Y" || s == "1")
                            value = true;
                        else if (s == "F" || s == "FALSE" || s == "N" || s == "0")
                            value = false;
                        else
                        {
                            Toast.Show("Enter T or F");
                            e.Cancel = true;
                            return;
                        }
                    }

                    arrayRS.Element.Value = value;

                    if (grid.SelectedItem is SimpleDataRow simpleRow && !string.IsNullOrWhiteSpace(fieldName))
                    {
                        simpleRow.Values[fieldName] = value ?? DBNull.Value;
                        var current = grid.SelectedItem;
                        grid.SelectedItem = null;
                        grid.SelectedItem = current;
                    }
                }
            }
            else
            {
                Toast.Show("No record source available");
                e.Cancel = true;
            }

            AppIO.DebugLog($"END CellEditEnding");
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        // Fires after a cell has exited edit mode. This is the event that tells you which cell just changed.
        private async void Grid_CellEditEnded(object? sender, Avalonia.Controls.DataGridCellEditEndedEventArgs e)
        {
            AppIO.DebugLog("---- Grid_CellEditEnded");

            GridCellInEdit = false;

            if (e.EditAction != Avalonia.Controls.DataGridEditAction.Commit)
            {
                AppIO.DebugLog("---- END Grid_CellEditEnded (not commit)");
                return;
            }

            int colIdx = grid.Columns.IndexOf(e.Column);
            int rowIdx = e.Row != null ? e.Row.Index : -1;

            // The first column (0) is the row marker and always exists (but may not be visible)
            if (colIdx < 1 || rowIdx < 0)
            {
                AppIO.DebugLog("---- END Grid_CellEditEnded (invalid index)");
                return;
            }

            object? newValue = await Grid_GetCurrentCellValue(colIdx - 1); // We have one extra column in the grid

            AppIO.DebugLog($"Cell changed – Row: {rowIdx + 1}, Col: {colIdx + 1}, Value: {newValue}");

            Program.CurrentApp.ParameterClassList.Clear();
            AppHelper.LoadTokenValToParameters(new(rowIdx + 1));   // nRow
            AppHelper.LoadTokenValToParameters(new(colIdx + 1));   // nCol
            AppHelper.LoadTokenValToParameters(new(newValue));     // uValue

            AppIO.DebugLog($"Calling afterrowcolchange with parameters: Row={rowIdx + 1}, Col={colIdx + 1}, Value={newValue}");

            await _CallMethod("afterrowcolchange");

            AppIO.DebugLog("---- END Grid_CellEditEnded");
        }

        /* ------------------------------------------------------------------------------------------*
         * Cell movement causes an update to the grid and underlying table
         * ------------------------------------------------------------------------------------------*/
        private async void Grid_CurrentCellChanged(object? sender, EventArgs e)
        {
            AppIO.DebugLog($"---- Grid_CurrentCellChanged current column: {grid.CurrentColumn?.Tag}");

            // Ignore the marker column
            if (grid.CurrentColumn?.Tag is string tag && tag == "__MARKER__")
                return;

            AppIO.DebugLog($"Grid_CurrentCellChanged current column: {grid.SelectedIndex}");
            if (grid.CurrentColumn is null || grid.SelectedIndex < 0)
                return;

            // Give the DataGrid a moment to finish its own selection painting
            await Task.Delay(1);

            int track = 1;

            // Grid Tracking
            try
            {
                // Table? Move to the correct row
                if (thisWorkArea is not null)
                    await thisWorkArea.DBFGotoRecord(grid.SelectedIndex + 1);

                track++;

                // Get current row/column information from grid
                if (grid.SelectedItem is SimpleDataRow row)
                    GridCurrentRow = row.RowNumber;

                track++;

                if (grid.CurrentColumn.Tag is int colNo)
                    GridCurrentColumn = colNo;
            }
            catch (Exception ex)
            {
                AppIO.DebugLog($"Error in Grid Tracking section {track} : {ex.Message}");
            }

            // Move the ">" current-row marker
            UpdateCurrentMarker();

            AppIO.DebugLog($"---- END Grid_CurrentCellChanged");
        }



        /* ------------------------------------------------------------------------------------------*
         * Returns the value of the currently selected/focused or specified cell.
         * 
         * Columns may have been reordered by the user, so we never trust the visual index in 
         * grid.Columns.  We match against the logical columnnumber stored on the XBase column 
         * object and then use that column’s recordsource as the key into the SimpleDataRow.Values 
         * dictionary.
         * ------------------------------------------------------------------------------------------*/
        /// <summary>
        /// Returns the value of the currently selected/focused or specified cell.
        /// </summary>
        public async Task<object?> Grid_GetCurrentCellValue(int colIdx = -1)
        {
            AppIO.DebugLog($"---- Grid_GetCurrentCellValue: colIdx={colIdx}, selectedIndex={grid.SelectedIndex}");

            colIdx = colIdx < 0 ? grid.SelectedIndex : colIdx;

            if (grid == null || colIdx < 0 || colIdx >= grid.Columns.Count)
                return null;

            // Get the column
            Avalonia.Controls.DataGridColumn currectColumn = grid.Columns[colIdx];

            // ------------------------------------------------------------------
            // 1. Decide which logical columnnumber we are looking for
            // ------------------------------------------------------------------
            int targetColNum = 0;

            if (currectColumn.Tag is int tagVal)
            {
                // Tag was set in SetGridFinal to the original (setup-time) index
                targetColNum = tagVal;
            }
            else if (currectColumn.Tag is string s && s == "__MARKER__")
            {
                // Marker column – no data value
                return null;
            }
            else
            {
                // Fallback: visual index, adjusting for the marker column that lives at index 0
                //int visualIdx = currectColumn.IndexOf(currectColumn);
                //targetColNum = visualIdx > 0 ? visualIdx - 1 : 0;
                AppIO.DebugLog($"OOPS");
            }

            // ------------------------------------------------------------------
            // 2. Walk the Objects list and find the column with matching columnnumber
            // ------------------------------------------------------------------
            JAXObjects.Token colCountTk = await me.GetProperty("columncount");
            int colCount = colCountTk.AsInt();

            string? dataColumnName = null;

            for (int i = 0; i < colCount; i++)
            {
                JAXObjectWrapper? col = await me.GetObject(i);
                if (col is null)
                    continue;

                JAXObjects.Token colNumTk = await col.GetProperty("columnnumber");
                if (colNumTk.AsInt() == targetColNum)
                {
                    JAXObjects.Token rsTk = await col.GetProperty("recordsource");
                    dataColumnName = rsTk.AsString();
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(dataColumnName))
            {
                AppIO.DebugLog($"GetCurrentCellValue: could not find column with columnnumber = {targetColNum}");
                return null;
            }

            // ------------------------------------------------------------------
            // 3. Pull the value from the current SimpleDataRow
            // ------------------------------------------------------------------
            if (grid.SelectedItem is SimpleDataRow row)
            {
                // Exact match first
                if (row.Values.TryGetValue(dataColumnName, out object? val))
                    return val;

                // Case-insensitive fallback (field names are often Proper-cased)
                foreach (var kvp in row.Values)
                {
                    if (string.Equals(kvp.Key, dataColumnName, StringComparison.OrdinalIgnoreCase))
                        return kvp.Value;
                }
            }

            AppIO.DebugLog($"END GetCurrentCellValue");
            return null;
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        /// <summary>
        /// Returns the currently focused/selected cell info (Avalonia equivalent of DataGridView.CurrentCell)
        /// Works with the Dictionary-based ItemsSource used in your LoadArrayIntoGrid()
        /// </summary>
        public static (int RowIndex, int ColumnIndex, object? CellValue) Grid_GetSelectedCellInfo(Avalonia.Controls.DataGrid grid)
        {
            AppIO.DebugLog($"---- Grid_GetSelectedCellInfo: selectedIndex={grid.SelectedIndex}, currentColumn={(grid.CurrentColumn != null ? grid.CurrentColumn.Header?.ToString() : "null")}");

            if (grid == null || grid.SelectedIndex < 0 || grid.CurrentColumn == null)
            {
                return (-1, -1, null);
            }
            int rowIndex = grid.SelectedIndex;
            int columnIndex = grid.Columns.IndexOf(grid.CurrentColumn);
            if (columnIndex < 0)
                return (rowIndex, -1, null);
            // Get value from the Dictionary row (exact match to your dynamic grid)
            if (grid.SelectedItem is Dictionary<string, object> rowDict)
            {
                string key = columnIndex.ToString();
                object? value = rowDict.ContainsKey(key) ? rowDict[key] : null;
                return (rowIndex, columnIndex, value);
            }

            AppIO.DebugLog($"END Grid_GetSelectedCellInfo");

            // Fallback for strongly-typed objects (e.g. Person class)
            return (rowIndex, columnIndex, "Strongly-typed value");
        }



        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        // Added: Handler for bubbled clicks (e.g., from button or link columns)
        private async void Grid_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
        {

            if (e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed)
            {
                AppIO.DebugLog("---- Grid_PointerPressed - Left button pressed");

                // If the click was on the marker column, force the current column away from it
                if (grid.CurrentColumn?.Tag is string tag && tag == "__MARKER__")
                {
                    // TODO - do anything that's supposed to happen here

                    // Move to column 1
                    if (grid.Columns.Count > 1)
                        grid.CurrentColumn = grid.Columns[1];
                }
                else
                {
                    // Are we in edit


                    // TODO - Need to call the click method of the current column
                    await _CallMethod("click");
                }

                AppIO.DebugLog($"END Grid_PointerPressed");
            }
        }


        /* ------------------------------------------------------------------------------------------*
         * ADDCOLUMN(x)
         * Add a column where x is a numeric value indicating the type of column 
         * to add. If columncount is 0 then it becomes Column1. Setting column 
         * count to a higher number will simply add columns after.
         *
         * ------------------------------------------------------------------------------------------*/
        public async Task<int> AddColumn(int type, string header, string binding)
        {
            AppIO.DebugLog($"---- Grid AddColumn: type={type}, header={header}, binding={binding}");

            // Set the columntype parameter
            List<ParameterClass> p = new List<ParameterClass>();
            ParameterClass colType = new ParameterClass();
            colType.token.Element.Value = type;
            colType.Type = "N";
            colType.PName = "columntype";
            p.Add(colType);

            // Create the column based on type
            string colName = $"Column{grid.Columns.Count + 1}";
            JAXObjectWrapper colObj = new JAXObjectWrapper(Program.CurrentApp, "column", colName, p);

            await colObj.SetProperty("columnnumber", grid.Columns.Count);
            UserProperties["objects"].Add(colObj);

            // Add the created column from the wrapper
            Avalonia.Controls.DataGridColumn col = (Avalonia.Controls.DataGridColumn)colObj.nvObject!;

            if (col is Avalonia.Controls.DataGridBoundColumn boundCol && !string.IsNullOrEmpty(binding))
            {
                boundCol.Binding = new Avalonia.Data.Binding(binding);
                AppIO.DebugLog($"Column bound to {binding}");
            }

            await colObj.SetProperty("recordsource", binding, 0);

            col.IsReadOnly = UserProperties["readonly"].AsBool();
            grid.Columns.Add(col);

            // Force the header AFTER Binding and after the column is in the grid
            JAXObjectWrapper? h = await colObj!.thisObject!.GetObject(0);
            if (h is not null)
            {
                JAXObjects.Token tk = await h.GetProperty("caption", 0);
                string captionToUse = tk.AsString();
                captionToUse = string.IsNullOrEmpty(header) ? captionToUse : JAXLib.Proper(header);
                await h.SetProperty("caption", captionToUse, 0);   // this calls SetHeader again
            }

            // If columncount<grid.columns.count then update it
            if (UserProperties["columncount"].AsInt() < grid.Columns.Count)
                UserProperties["columncount"].Element.Value = grid.Columns.Count;

            if (UserProperties["controlcount"].AsInt() < grid.Columns.Count)
                UserProperties["controlcount"].Element.Value = grid.Columns.Count;

            // Added: Refresh grid after addition
            grid.InvalidateVisual();

            AppIO.DebugLog("AddColumn: " + colName);
            return grid.Columns.Count;
        }


        /* ------------------------------------------------------------------------------------------*
         * Manually add a new column - grid does not actually change until the RowSource has been set
         * ------------------------------------------------------------------------------------------*/
        public override async Task<int> AddObject(JAXObjectWrapper value)
        {
            int err = 1903;

            AppIO.DebugLog($"---- Grid AddObject: {value.JOWName}, type={value.BaseClass}");

            // You can only add columns to a grid's objects list
            if (value.nvObject is not null && value.nvObject is Avalonia.Controls.DataGridColumn)
            {
                await value.SetProperty("columnnumber", grid.Columns.Count);

                // If everything is ok, add it to the Objects array
                UserProperties["objects"].Add(value);

                // Make sure controlcount stays up to date
                if (UserProperties["controlcount"].AsInt() < grid.Columns.Count)
                    UserProperties["controlcount"].Element.Value = grid.Columns.Count;

                // Make sure columncount stays up to date
                if (UserProperties["columncount"].AsInt() < grid.Columns.Count)
                    UserProperties["columncount"].Element.Value = grid.Columns.Count;

                value.SetParent(me);

                // If the grid is already rendered, then set it up again
                // if (PrivateProperties["rendered"].AsBool())
                //     SetUpGrid();

                err = 0;
            }

            if (err > 0)
            {
                // Something went wrong
                _AddError(err, 0, string.Empty, Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure);

                if (string.IsNullOrWhiteSpace(Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure))
                    AppErrorHandling.SetError(err, $"{err}|", System.Reflection.MethodBase.GetCurrentMethod()!.Name);
            }

            AppIO.DebugLog($"END Grid_AddObject");

            return err > 0 ? -1 : grid.Columns.Count;
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        public override async Task<int> _CallMethod(string methodName)
        {
            int results = 0;
            string msg = string.Empty;
            methodName = methodName.ToLower();
            Program.CurrentApp.ReturnValue.Element.Value = true;

            //AppIO.DebugLog($"Grid _CallMethod: {methodName}");

            try
            {
                if (Methods.ContainsKey(methodName))
                {
                    string cCode = Methods[methodName].CompiledCode;
                    // Create a new App.Levels and execute the code
                    if (cCode.Length > 0)
                        results = await base._CallMethod(methodName);
                    else
                    {
                        switch (methodName)
                        {
                            case "addcolumn":
                                // Should be just one parameter
                                if (Program.CurrentApp.ParameterClassList.Count > 1)
                                    results = 94;
                                else
                                {
                                    JAXObjects.Token tk = new();
                                    if (Program.CurrentApp.ParameterClassList.Count == 1)
                                    {
                                        object? obj = AppHelper.GetParameterValue(Program.CurrentApp.ParameterClassList[0]);
                                        if (obj is null)
                                            tk.Element.MakeNull();
                                        else
                                            tk.Element.Value = obj;
                                    }
                                    if (tk.Element.Type.Equals("N"))
                                    {
                                        // 0:Text, 1:Checkbox, 2:Image, 3:ComboBox, 4:Link, 5: Button, 6: Spinner
                                        // Masked TextBox LATER?-> 7: Numeric, 8:DateTime, 9:Date, 10:Masked, 11:Currency
                                        if (JAXLib.Between(tk.AsInt(), 0, 6))
                                        {
                                            await AddColumn(tk.AsInt(), string.Empty, string.Empty);
                                        }
                                        else
                                            results = 11;
                                    }
                                }
                                break;


                            default:
                                results = await base._CallMethod(methodName);
                                break;
                        }
                    }
                }
                else
                {
                    msg = methodName;
                    results = 6501;
                }
            }
            catch (Exception ex)
            {
                results = 9999;
                msg = ex.Message;
            }

            if (results > 0)
            {
                _AddError(results, 0, msg, Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure);
                if (string.IsNullOrWhiteSpace(Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure))
                    AppErrorHandling.SetError(results, $"{results}|{msg}|{methodName}", System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                Program.CurrentApp.ReturnValue.Element.Value = false;
                results = -1;
            }
            return results;
        }


        /* ------------------------------------------------------------------------------------------*
         * SHOW has an override which selects the table in the current
         * work area (if one exists) if the recordsourcetype is set to -1.
         * ------------------------------------------------------------------------------------------*/
        public override async Task<int> DoDefault(string methodName)
        {
            int results = 0;
            string msg = string.Empty;
            methodName = methodName.ToLower();

            //AppIO.DebugLog($"Grid DoDefault: {methodName} for {GridCurrentColumn}");

            try
            {
                if (Methods.ContainsKey(methodName))
                {
                    string cCode = Methods[methodName].CompiledCode;

                    // Create a new App.Levels and execute the code
                    if (cCode.Length > 0)
                        results = await base._CallMethod(methodName);
                    else
                    {
                        switch (methodName)
                        {
                            case "autofit":
                                //grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
                                //grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
                                //if (grid.Columns.Count > 0)
                                //{
                                // // First make all columns size to content
                                // foreach (DataGridViewColumn col in grid.Columns)
                                // col.MinimumWidth = 35;
                                // // Then override the last column (or whichever you prefer) to fill
                                // grid.Columns[grid.Columns.Count - 1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                                //}
                                break;

                            case "refresh":
                                grid.InvalidateVisual();
                                break;

                            case "afterrowcolchange":
                            case "beforerowcolchange":
                            case "scrolled":
                                break;

                            default:
                                results = await base.DoDefault(methodName);
                                break;
                        }
                    }
                }
                else
                    results = 6501;
            }
            catch (Exception ex)
            {
                results = 9999;
                msg = ex.Message;
            }
            if (results > 0)
            {
                _AddError(results, 0, msg, Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure);
                if (string.IsNullOrWhiteSpace(Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure))
                    AppErrorHandling.SetError(results, $"{results}|{msg}", System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                results = -1;
            }
            return results;
        }



        /* ------------------------------------------------------------------------------------------*
         * GetProperty method returns
         * 0 = Successfully returning value
         * -1 = Error code
         * ------------------------------------------------------------------------------------------*/
        public override async Task<JAXObjects.Token> GetProperty(string propertyName, int idx)
        {
            int result = 0;
            JAXObjects.Token returnToken = new();
            propertyName = propertyName.ToLower();

            AppIO.DebugLog($"Grid GetProperty: {propertyName}, idx={idx}");

            if (UserProperties.ContainsKey(propertyName))
            {
                // Visual object common property handler
                switch (propertyName)
                {
                    case "controlcount":
                    case "columncount":
                        returnToken.Element.Value = grid.Columns.Count;
                        result = 9;
                        break;

                    default:
                        returnToken = await base.GetProperty(propertyName, idx);
                        result = returnToken.Element.IsNull() ? 1 : 0;
                        break;
                }

                if (JAXLib.Between(result, 0, 10))
                {
                    if (result < 9)
                        returnToken = UserProperties[propertyName];

                    result = 0;
                }
            }
            else
                result = 1559;

            if (result > 10)
            {
                _AddError(result, 0, string.Empty, Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure);
                if (string.IsNullOrWhiteSpace(Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure))
                    AppErrorHandling.SetError(result, $"{result}|", System.Reflection.MethodBase.GetCurrentMethod()!.Name);

                returnToken.Element.MakeNull();
            }
            else
                result = 0;

            AppIO.DebugLog($"END GetProperty");

            return returnToken;
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        // Add this in when something needs to be done after being rendered onto the form
        public override void PostRender()
        {
            SetGridEvents();
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        public void SetGridEvents()
        {
            AppIO.DebugLog("---- Grid Setting events");
            SetEvents();

            // Added: Subscribe to grid events for bubbling from columns
            // Cell edit completion (fires when user leaves the cell or presses Enter)
            grid.CellEditEnding -= Grid_CellEditEnding;
            grid.CellEditEnding += Grid_CellEditEnding;

            grid.CellEditEnded -= Grid_CellEditEnded;
            grid.CellEditEnded += Grid_CellEditEnded;

            grid.CurrentCellChanged -= Grid_CurrentCellChanged;
            grid.CurrentCellChanged += Grid_CurrentCellChanged;

            // Track what rows are visible in grid
            grid.LoadingRow -= OnLoadingRow;
            grid.LoadingRow += OnLoadingRow;

            grid.UnloadingRow -= OnUnloadingRow;
            grid.UnloadingRow += OnUnloadingRow;


            // Key Down handler (tunneling lets you see the key before the grid)
            // Clean any previous tunnel subscription so we don't stack handlers
            grid.RemoveHandler(Avalonia.Input.InputElement.KeyDownEvent, Grid_KeyDown);

            // Add this (tunnel = see it before DataGrid / editor consumes it)
            grid.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, Grid_KeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);


            // Added: General click handler for bubbled events (e.g., from button/link columns)
            grid.PointerPressed -= Grid_PointerPressed;
            grid.PointerPressed += Grid_PointerPressed;

            // Only edit when cell is clicked (not when row is clicked)
            grid.CellPointerPressed -= Grid_CellPointerPressed;
            grid.CellPointerPressed += Grid_CellPointerPressed;

            doPostInitSetup = false;

            // Prevent the marker column from ever becoming CurrentColumn
            grid.CurrentCellChanged += (s, e) =>
            {
                if (grid.CurrentColumn != null &&
                    grid.CurrentColumn.Tag is string tag &&
                    tag == "__MARKER__")
                {
                    // Move focus to the first real data column
                    if (grid.Columns.Count > 1)
                        grid.CurrentColumn = grid.Columns[1];
                }
            };

            // Block beginning an edit on the marker column
            //grid.BeginningEdit += (s, e) =>
            //{
            //    if (e.Column?.Tag is string tag && tag == "__MARKER__")
            //        e.Cancel = true;
            //};
            grid.BeginningEdit -= Grid_BeginningEdit;
            grid.BeginningEdit += Grid_BeginningEdit;

            Avalonia.Controls.Canvas.SetLeft(grid, UserProperties["left"].AsInt());
            Avalonia.Controls.Canvas.SetTop(grid, UserProperties["top"].AsInt());

            var currentCellStyle = new Avalonia.Styling.Style(
                x => x.OfType<Avalonia.Controls.DataGridCell>().Class(":current"));

            currentCellStyle.Setters.Add(
                new Avalonia.Styling.Setter(
                    Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty,
                    new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(173, 216, 230)))); // LightBlue

            grid.Styles.Add(currentCellStyle);

            AppIO.DebugLog($"END SetGridEvents");
        }

        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        private void Grid_BeginningEdit(object? sender, Avalonia.Controls.DataGridBeginningEditEventArgs e)
        {
            if (e.Column?.Tag is string tag && tag == "__MARKER__")
            {
                e.Cancel = true;
                return;
            }

            if (e.Column is Avalonia.Controls.DataGridBoundColumn boundCol && boundCol.IsReadOnly)
            {
                Toast.Show("This column is read-only.");
                e.Cancel = true;
                return;
            }

            if (UserProperties["readonly"].AsBool())
            {
                Toast.Show("Grid is read-only.");
                e.Cancel = true;
                return;
            }

            GridCellInEdit = true;
            AppIO.DebugLog("---- Grid_BeginningEdit: edit started");
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        private void Grid_CellPointerPressed(object? sender, Avalonia.Controls.DataGridCellPointerPressedEventArgs e)
        {
            AppIO.DebugLog("---- Grid_CellPointerPressed");

            if (e.PointerPressedEventArgs.GetCurrentPoint(grid).Properties.IsLeftButtonPressed == false)
                return;

            if (e.Column?.Tag is string tag && tag == "__MARKER__")
                return;

            if (e.Column is Avalonia.Controls.DataGridBoundColumn boundCol && boundCol.IsReadOnly)
            {
                Toast.Show("This column is read-only.");
                return;
            }

            if (UserProperties["readonly"].AsBool())
            {
                Toast.Show("Grid is read-only.");
                return;
            }

            if (e.Row?.DataContext is not null)
                grid.SelectedItem = e.Row.DataContext;

            grid.CurrentColumn = e.Column;
            e.Cell?.Focus();

            grid.BeginEdit();

            AppIO.DebugLog("---- END Grid_CellPointerPressed");
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        private void ApplyAutoSizeMode(int mode)
        {
            if (grid == null || grid.Columns.Count == 0)
                return;

            AppIO.DebugLog($"---- Grid ApplyAutoSizeMode: {mode} while on parent '{me.Parent?.JOWName}'");

            switch (mode)
            {
                case 2: // Fixed widths (fallback)
                    for (int i = 0; i < grid.Columns.Count; i++)
                    {
                        grid.Columns[i].Width = new Avalonia.Controls.DataGridLength(150, Avalonia.Controls.DataGridLengthUnitType.Pixel);
                    }
                    break;

                default:    // Auto / Size to content
                    foreach (var column in grid.Columns)
                    {
                        if (column is Avalonia.Controls.DataGridBoundColumn boundColumn)
                        {
                            boundColumn.Width = Avalonia.Controls.DataGridLength.Auto;  // Avalonia auto-sizing
                        }
                        else
                        {
                            column.Width = Avalonia.Controls.DataGridLength.Auto;
                        }
                    }
                    break;
            }

            grid.InvalidateVisual();
            grid.InvalidateMeasure();
            grid.InvalidateArrange();
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        // Call this after data binding or column changes
        public async Task AutoFitColumns()
        {
            if (grid == null)
                return;

            ApplyAutoSizeMode(UserProperties["allowautocolumnfit"].AsInt());
            await Task.Delay(50); // Small delay for layout pass
            grid.UpdateLayout();
        }


        /* ------------------------------------------------------------------------------------------*
         * Handle the commmon properties by calling the base and then
         * handle the special cases.
         *
         * Return result from XBase_Visual_Class
         * 0 - Successfully proccessed
         * 1 - Did not process
         * 2 - Requires special processing
         * >10 - Error code
         *
         *
         * Return from here
         * 0 - Successfully processed
         * >0 - Error Code
         *
         * ------------------------------------------------------------------------------------------*/
        public override async Task<int> SetProperty(string propertyName, object objValue, int objIdx)
        {
            int result = 0;
            string msg = "";

            propertyName = propertyName.ToLower();
            JAXObjects.Token tk = new();
            tk.Element.Value = objValue;

            AppIO.DebugLog($"---- Grid SetProperty: {propertyName}, value={objValue}, idx={objIdx}");

            if (UserProperties.ContainsKey(propertyName))
            {
                if (UserProperties[propertyName].Protected)
                {

                    result = 3026;
                }
                else
                {
                    result = 0;
                    // First, we check to make sure that the property exists
                    if (UserProperties.ContainsKey(propertyName))
                    {
                        // Visual object common property handler
                        switch (propertyName)
                        {
                            case "allowaddnew":
                                if (tk.Element.Type.Equals("L") == false)
                                    result = 11;
                                break;

                            case "allowautocolumnfit":
                                if (tk.Element.Type.Equals("N"))
                                    ApplyAutoSizeMode(tk.AsInt());
                                else
                                    result = 11;
                                break;

                            case "autocellselection":
                                if (tk.Element.Type.Equals("L") == false)
                                    result = 11;
                                break;

                            case "allowheaderresizing":
                                if (tk.Element.Type.Equals("L"))
                                    grid.CanUserResizeColumns = tk.AsBool();
                                else
                                    result = 11;
                                break;

                            case "allowrowresizing":
                                if (tk.Element.Type.Equals("L"))
                                    grid.RowHeight = tk.AsBool() ? Double.NaN : UserProperties["rowheight"].AsInt();
                                else
                                    result = 11;
                                break;

                            case "columncount":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    int newCount = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                    if (newCount < grid.Columns.Count)
                                    {
                                        // Subtract from the end
                                        int pos = grid.Columns.Count - 1;
                                        while (newCount < grid.Columns.Count)
                                        {
                                            // Find the reference JAXObjectWrapper
                                            JAXObjectWrapper? obj = await GetObject(pos);
                                            if (obj is null)
                                                result = 1901;
                                            else
                                            {
                                                if (obj.Class.Equals("column", StringComparison.OrdinalIgnoreCase))
                                                {
                                                    // Remove them both
                                                    RemoveObject(pos--);
                                                    grid.Columns.RemoveAt(grid.Columns.Count - 1);
                                                }
                                            }
                                        }
                                    }
                                    else
                                    {
                                        // Add more if needed
                                        while (newCount > grid.Columns.Count)
                                        {
                                            await AddColumn(0, string.Empty, string.Empty);
                                        }
                                    }
                                }
                                else
                                    result = 11;
                                break;

                            case "deletemark":
                                if (tk.Element.Type.Equals("L"))
                                {
                                    if (tk.AsBool())
                                    {
                                        if (UserProperties["recordsource"].AsBool() == false)
                                        {
                                            grid.RowHeaderWidth = 10;
                                            grid.HeadersVisibility = Avalonia.Controls.DataGridHeadersVisibility.All;
                                        }
                                    }
                                    else
                                    {
                                        //if (UserProperties["recordsource"].AsBool() == false)
                                        // grid.RowHeadersVisible = false;
                                    }
                                }
                                else
                                    result = 11;
                                break;

                            case "dragmode":
                                if (tk.Element.Type.Equals("N"))
                                    Avalonia.Input.DragDrop.SetAllowDrop(grid, tk.AsInt() == 0);
                                else
                                    result = 11;
                                break;

                            case "gridlinecolor":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                    clr = clr > 16843008 ? 16843008 : clr;
                                    objValue = clr;
                                    grid.HorizontalGridLinesBrush = new Avalonia.Media.SolidColorBrush(XClass_AuxCode.IntToAvColor(JAXUtilities.ReturnColorInt(clr)));
                                    grid.VerticalGridLinesBrush = new Avalonia.Media.SolidColorBrush(XClass_AuxCode.IntToAvColor(JAXUtilities.ReturnColorInt(clr)));
                                }
                                else
                                    result = 11;
                                break;

                            case "gridlinewidth":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    //grid.CellPainting -= dataGridView1_CellPainting;
                                    int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                    clr = clr > 16 ? 16 : clr;
                                    //grid.GridLineWidth = clr;
                                    objValue = clr;
                                    switch (clr)
                                    {
                                        case 0:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.None;
                                            break;
                                        case 1:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.Horizontal;
                                            break;
                                        default:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.All;
                                            break;
                                    }
                                    grid.InvalidateVisual();
                                }
                                else
                                    result = 11;
                                break;

                            case "gridlines":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    //grid.CellPainting -= dataGridView1_CellPainting;
                                    int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                    clr = clr > 3 ? 3 : clr;
                                    objValue = clr;
                                    switch (clr)
                                    {
                                        case 0:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.None;
                                            break;
                                        case 1:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.Horizontal;
                                            break;
                                        case 2:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.Vertical;
                                            break;
                                        default:
                                            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.All;
                                            break;
                                    }
                                    grid.InvalidateVisual();
                                }
                                else
                                    result = 11;
                                break;

                            case "headerheight":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    int clr = tk.AsInt();
                                    clr = clr < 0 ? 0 : clr;
                                    clr = clr > 256 ? 256 : clr;
                                    objValue = clr;
                                    grid.ColumnHeaderHeight = clr;
                                }
                                else
                                    result = 11;
                                break;

                            case "highlight":
                                //if (tk.Element.Type.Equals("L"))
                                //{
                                // if (tk.AsBool())
                                // {
                                // grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(UserProperties["backcolor"].AsInt());
                                // grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(UserProperties["forecolor"].AsInt());
                                // }
                                // else
                                // {
                                // grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(UserProperties["highlightbackcolor"].AsInt());
                                // grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(UserProperties["highlightforecolor"].AsInt());
                                // }
                                //}
                                //else
                                // result = 11;
                                break;

                            case "hilightbackcolor":
                                //if (tk.Element.Type.Equals("N"))
                                //{
                                // int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                // clr = clr > 16843008 ? 16843008 : clr;
                                // objValue = clr;
                                // grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(clr);
                                //}
                                //else
                                // result = 11;
                                break;

                            case "hilightforecolor":
                                //if (tk.Element.Type.Equals("N"))
                                //{
                                // int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                // clr = clr > 16843008 ? 16843008 : clr;
                                // objValue = clr;
                                // grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(clr);
                                //}
                                //else
                                // result = 11;
                                break;

                            case "highlightrow":
                                //if (tk.Element.Type.Equals("L"))
                                //{
                                // if (tk.AsBool())
                                // grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                                // else
                                // grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
                                //}
                                //else
                                // result = 11;
                                break;

                            case "readonly":
                                if (tk.Element.Type.Equals("L"))
                                {
                                    for (int i = 0; i < grid.Columns.Count; i++)
                                    {
                                        if (tk.AsBool())
                                            grid.Columns[i].IsReadOnly = true;  // Set columns to readonly
                                        else
                                        {
                                            // Put readonly back to column setting
                                            JAXObjects.Token obj = UserProperties["objects"];
                                            JAXObjectWrapper jow = (JAXObjectWrapper)obj._avalue[i].Value;
                                            JAXObjects.Token tok = await jow.GetProperty("readonly");
                                            if (tok.Element.Type.Equals("L"))
                                                grid.Columns[i].IsReadOnly = tok.AsBool();
                                        }
                                    }
                                }
                                break;

                            case "recordmark":
                                if (tk.Element.Type.Equals("L"))
                                {
                                    if (tk.AsBool())
                                    {
                                        grid.HeadersVisibility = Avalonia.Controls.DataGridHeadersVisibility.All; // show both
                                        grid.RowHeaderWidth = 43;
                                    }
                                    else
                                    {
                                        if (UserProperties["deletemark"].AsBool())
                                        {
                                            grid.HeadersVisibility = Avalonia.Controls.DataGridHeadersVisibility.All; // show both
                                            grid.RowHeaderWidth = 10;
                                        }
                                        else
                                        {
                                            grid.HeadersVisibility = Avalonia.Controls.DataGridHeadersVisibility.Column; // hide row headers (recommended)
                                        }
                                    }
                                }
                                else
                                    result = 11;
                                break;

                            case "recordsourcetype":
                                // If there is a record source, then bind the data
                                // using the value provided to bind a
                                // <0 - No record source
                                // 0 - Table
                                // 1 - Alias
                                // 2 - Prompt
                                // 3 - Qry File
                                // 4 - SQL Select
                                // 5 - Array
                                if (tk.Element.Type.Equals("N"))
                                {
                                    if (JAXLib.Between(tk.AsInt(), 0, 5))
                                    {
                                        if (string.IsNullOrWhiteSpace(UserProperties["recordsource"].AsString()) == false)
                                        {
                                            AppIO.DebugLog($"Setting recordsourcetype to {tk.AsInt()}");

                                            string alias = UserProperties["recordsource"].AsString();

                                            if (alias.Contains("&"))
                                            {
                                                // Macro expansion needed
                                            }

                                            if (alias.Contains('('))
                                            {
                                                // Expression, so math it out
                                            }

                                            if (result == 0 && string.IsNullOrWhiteSpace(alias))
                                                result = 11;

                                            if (result == 0)
                                            {
                                                switch (tk.AsInt())
                                                {
                                                    case 0:
                                                        // Look for the table in the current folder list
                                                        // If not found, then check for it if there is a current database

                                                        if (result == 0)
                                                        {
                                                            if (Program.CurrentApp.CurrentDS.IsWorkArea(alias))
                                                            {
                                                                Program.CurrentApp.CurrentDS.SelectWorkArea(alias);
                                                                result = await SetTableBinding();
                                                                await AutoFitColumns();
                                                            }
                                                            else
                                                            {
                                                                result = 13;
                                                                msg = alias;
                                                            }

                                                        }
                                                        break;

                                                    case 1:
                                                        // Look for the alias and bind it
                                                        // We may have an alias so try to open it up
                                                        if (Program.CurrentApp.CurrentDS.IsWorkArea(alias))
                                                        {
                                                            Program.CurrentApp.CurrentDS.SelectWorkArea(alias);
                                                            result = await SetTableBinding();
                                                            await AutoFitColumns();
                                                        }
                                                        else
                                                        {
                                                            result = 13;
                                                            msg = alias;
                                                        }
                                                        break;

                                                    case 2:
                                                        // Prompt for a record source (great for a generic browse window)
                                                        break;

                                                    case 3:
                                                        // Load the Query file and execute it then
                                                        // bind the data to the grid
                                                        break;

                                                    case 4:
                                                        // We should have a SQL statement
                                                        string SQLSelect = alias;
                                                        if (SQLSelect.Contains(" ") == false)
                                                        {
                                                            // look for a sql statement in a variable
                                                            JAXObjects.Token sql = await AppVars.GetVarFromExpression(SQLSelect, null);
                                                            if (sql.Element.Type.Equals("C"))
                                                                SQLSelect = sql.AsString();
                                                            else
                                                                result = 11;
                                                        }

                                                        if (result == 0 && SQLSelect[..7].Equals("SELECT ", StringComparison.OrdinalIgnoreCase))
                                                        {
                                                            // Execute the sql select and bind that data
                                                        }
                                                        else
                                                            result = 11;
                                                        break;

                                                    case 5:
                                                        // Try to bind the record source to an array
                                                        arrayRS = await AppVars.GetVarToken(alias);

                                                        // Did it return an array?
                                                        if (arrayRS.TType.Equals("A"))
                                                        {
                                                            // Load the grid from the array
                                                            await SetArrayBinding(arrayRS);
                                                        }
                                                        else
                                                        {
                                                            // No, so reset and give error
                                                            result = 234;
                                                            arrayRS = null;
                                                        }
                                                        break;
                                                }

                                                if (result == 0)
                                                    grid.InvalidateVisual();
                                            }
                                        }
                                    }
                                    else
                                    {
                                        if (tk.AsInt() == -1 && (InInit || UserProperties["recordsource"].AsInt() == -1))
                                        {
                                            //ResetGridToBlank();
                                            UserProperties["recordsource"].Element.Value = string.Empty;
                                        }
                                        else
                                            result = 41; // Illegal value
                                    }
                                }
                                else
                                    result = 11;

                                if (result == 0)
                                    grid.UpdateLayout();
                                break;

                            case "rowheight":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    int clr = tk.AsInt();
                                    clr = clr < 0 ? 0 : clr;
                                    clr = clr > 256 ? 256 : clr;
                                    grid.RowHeight = clr;
                                    objValue = clr;
                                }
                                else
                                    result = 11;
                                break;

                            case "scrollbars":
                                if (tk.Element.Type.Equals("N"))
                                {
                                    int sb = tk.AsInt();
                                    sb = sb < 0 ? 0 : sb;
                                    switch (sb)
                                    {
                                        case 0:
                                            grid.HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
                                            grid.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
                                            break;
                                        case 1:
                                            grid.HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Visible;
                                            grid.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
                                            break;
                                        case 2:
                                            grid.HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
                                            grid.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Visible;
                                            break;
                                        default:
                                            sb = 3;
                                            grid.HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Visible;
                                            grid.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Visible;
                                            break;
                                    }

                                    objValue = sb;
                                    grid.InvalidateVisual();
                                }
                                else
                                    result = 11;
                                break;

                            case "selecteditembackcolor":
                                //if (tk.Element.Type.Equals("N"))
                                //{
                                // int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                // clr = clr > 16843008 ? 16843008 : clr;
                                // objValue = clr;
                                // grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(clr);
                                //}
                                //else
                                // result = 11;
                                break;

                            case "selecteditemforecolor":
                                //if (tk.Element.Type.Equals("N"))
                                //{
                                // int clr = tk.AsInt() < 0 ? 0 : tk.AsInt();
                                // clr = clr > 16843008 ? 16843008 : clr;
                                // objValue = clr;
                                // grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(clr);
                                //}
                                //else
                                // result = 11;
                                break;

                            case "value":
                                isProgrammaticChange = true;
                                isProgrammaticChange = false;
                                break;

                            default:
                                // Process standard properties
                                result = await base.SetProperty(propertyName, objValue, objIdx);

                                if (propertyName.Equals("visible"))
                                {
                                    grid.UpdateLayout();
                                    grid.InvalidateVisual();
                                }

                                if (result == 0)
                                    result = 9;
                                break;
                        }

                        // Do we process it?
                        if (JAXLib.Between(result, 0, 10))
                        {
                            // 9 == it already processed
                            if (result < 9)
                                UserProperties[propertyName].Element.Value = objValue;

                            result = 0;
                        }
                    }
                    else
                        result = 1559;
                }
            }
            else
                result = 1559;

            if (result > 0)
            {
                _AddError(result, 0, string.Empty, Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure);
                if (string.IsNullOrWhiteSpace(Program.CurrentApp.AppLevels[Program.CurrentApp.CurrentAppLevel].Procedure))
                    AppErrorHandling.SetError(result, $"{result}|", System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                result = -1;
            }

            AppIO.DebugLog($"END SetProperty");

            return result;
        }




        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        // Bind an array to the grid by putting it to a table of string based text columns.
        // Handling of values occurs in the browse/edit code.
        private async Task<int> SetArrayBinding(JAXObjects.Token aGrid)
        {
            int result = 0;

            AppIO.DebugLog($"---- Grid SetArrayBinding: {aGrid.AsString()}");

            // Prep the table
            _jaxTable = new();
            _rowRef = [];

            // Reset existing columns so we rebuild from the array dimensions
            await SetProperty("columncount", 0, 0);

            // Set up the columns in _jaxTable and create the matching grid columns
            // Use object so mixed types in a column are preserved
            for (int i = 1; i <= aGrid.Col; i++)
            {
                string colName = JAXLib.Proper($"Column{i}");
                _jaxTable.Columns.Add(colName, typeof(object));

                // Add the JAXBase column object (type 0) with header and binding name
                await AddColumn(0, colName, colName);
            }

            // Populate rows from the array – keep the real typed value
            for (int row = 1; row <= aGrid.Row; row++)
            {
                // Add a new row
                _jaxTable.Rows.Add();
                _rowRef.Add(row);

                // Populate it from the source array
                for (int col = 1; col <= aGrid.Col; col++)
                {
                    string name = _jaxTable.Columns[col - 1].ColumnName;
                    aGrid.SetElement(row, col);
                    object? raw = aGrid.Element.Value;
                    _jaxTable.Rows[^1][name] = raw ?? DBNull.Value;
                }
            }

            // Now call the grid setup (binds via DictionaryValueConverter, inserts marker, sets ItemsSource, etc.)
            await SetGridFinal();

            AppIO.DebugLog($"END SetArrayBinding");

            return result;
        }



        /* ------------------------------------------------------------------------------------------*
         * Set the dbf/cursor up with the grid.
         * 
         * If there are already columns defined, we use the existing definitions
         * If columncount=0, we use the entire table's non-system fields
         * 
         * ------------------------------------------------------------------------------------------*/
        private async Task<int> SetTableBinding()
        {
            int result = 0;

            // Populate JAXTABLE with sample columns and rows
            string alias = UserProperties["recordsource"].AsString();

            AppIO.DebugLog($"---- Grid SetTableBinding: {alias}");

            // We may need the original DS/WA later
            int currentDS = Program.CurrentApp.CurrentDataSession;
            int currentWA = Program.CurrentApp.CurrentDS.CurrentWorkArea();
            int thisWA = 0;

            // Get the requested WA.  If alias is empty then they want current WA
            thisWA = string.IsNullOrWhiteSpace(alias) ? currentWA : Program.CurrentApp.CurrentDS.GetWorkArea(alias);

            // Go to the alias of choice
            JAXDataSession thisDS = Program.CurrentApp.CurrentDS;
            Program.CurrentApp.CurrentDS.SelectWorkArea(currentWA);

            thisDBF = Program.CurrentApp.CurrentDS.CurrentWA.DbfInfo;
            thisWorkArea = Program.CurrentApp.CurrentDS.CurrentWA;

            if (thisDBF.DBFStream is null)
                throw new Exception(string.IsNullOrWhiteSpace(alias) ? "52|" : $"13|{alias}");

            // Reset the objects and columncount properties
            await SetProperty("columncount", 0, 0);

            // Prep the table
            _jaxTable = new();
            _rowRef = [];

            // Set up the columns
            for (int i = 0; i < thisDBF.FieldCount; i++)
            {
                JAXTables.FieldInfo fld = thisDBF.Fields[i];

                if (fld.SystemColumn == false)
                {
                    System.Type type = fld.FieldType switch
                    {
                        "L" => typeof(bool),
                        "N" => typeof(double),
                        "B" => typeof(double),
                        "F" => typeof(float),
                        "Y" => typeof(decimal),
                        "I" => typeof(int),
                        "D" => typeof(DateOnly),
                        "T" => typeof(DateTime),
                        _ => typeof(string),
                    };

                    _jaxTable.Columns.Add(JAXLib.Proper(fld.FieldName), type);

                    // Add the JAXBase column object type 0 with
                    // header (2nd param) and field name for
                    // binding to the column's text box
                    await AddColumn(0, fld.FieldName, fld.FieldName);
                }
            }

            // Add all rows to grid table
            // All filtering is handled behind the scenes for DELETED and FILTER settings.
            await thisWorkArea.DBFGotoRecord("top");

            for (int row = 1; row <= thisDBF.RecCount; row++)
            {
                // Add a new row
                _jaxTable.Rows.Add();
                _rowRef.Add(thisDBF.CurrentRecNo);

                // Populate it from the source table
                for (int col = 0; col < _jaxTable.Columns.Count; col++)
                {
                    // Copy each column in _jaxTable over
                    string name = _jaxTable.Columns[col].ColumnName;
                    _jaxTable.Rows[^1][name] = thisDBF.CurrentRow.Rows[0][name];
                }

                // Now mark if it's deleted
                if (thisDBF.currentRowIsDeleted)
                    _jaxTable.Rows[^1].Delete();

                // Skip to the next record
                await thisWorkArea.DBFSkipRecord(1);
            }

            await SetGridFinal();

            AppIO.DebugLog($"END SetTableBinding");

            return result;
        }



        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/

        private async Task SetGridFinal()
        {
            AppIO.DebugLog($"---- Grid SetGridFinal: {_jaxTable?.Rows.Count} rows, {_jaxTable?.Columns.Count} columns");

            // Build the row list
            var rowList = new System.Collections.ObjectModel.ObservableCollection<SimpleDataRow>();
            int rowNo = 0;

            foreach (System.Data.DataRow row in _jaxTable!.Rows)
            {
                var simpleRow = new SimpleDataRow();
                foreach (System.Data.DataColumn col in _jaxTable.Columns)
                    simpleRow.Values[col.ColumnName] = row[col] ?? DBNull.Value;

                // Keep track of row number and deletion value
                simpleRow.RowNumber = ++rowNo;
                simpleRow.Deleted = row.RowState == System.Data.DataRowState.Deleted;

                rowList.Add(simpleRow);
            }

            // ------------------------------------------------------------------
            // VFP-style record-mark column – ensure it exists exactly once
            // Shows ">" on the current row. Black background if the record is deleted.
            // ------------------------------------------------------------------
            Avalonia.Controls.DataGridColumn? markerCol = null;

            foreach (var c in grid.Columns)
            {
                if (c.Tag is string tag && tag == "__MARKER__")
                {
                    markerCol = c;
                    break;
                }
            }

            if (markerCol is null)
            {
                var markerTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<SimpleDataRow>((row, _) =>
                {
                    var border = new Avalonia.Controls.Border
                    {
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
                        [!Avalonia.Controls.Border.BackgroundProperty] = new Avalonia.Data.Binding(nameof(SimpleDataRow.Deleted))
                        {
                            Converter = new DeletedToBrushConverter()
                        }
                    };

                    var text = new Avalonia.Controls.TextBlock
                    {
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        FontWeight = Avalonia.Media.FontWeight.Bold,
                        [!Avalonia.Controls.TextBlock.TextProperty] = new Avalonia.Data.Binding(nameof(SimpleDataRow.IsCurrent))
                        {
                            Converter = new BoolToMarkerConverter()
                        }
                    };

                    border.Child = text;
                    return border;
                });

                markerCol = new Avalonia.Controls.DataGridTemplateColumn
                {
                    Header = "",
                    Tag = "__MARKER__",
                    Width = new Avalonia.Controls.DataGridLength(28),
                    IsReadOnly = true,
                    CanUserResize = false,
                    CanUserReorder = false,
                    CanUserSort = false,
                    IsVisible = true,
                    CellTemplate = markerTemplate
                };
                grid.Columns.Insert(0, markerCol);
            }

            // Keep track of original column number
            for (int i = 1; i < grid.Columns.Count; i++)
            {
                grid.Columns[i].Tag = i;
            }


            // ------------------------------------------------------------------
            // Re-bind the real data columns
            // ------------------------------------------------------------------
            var converter = new DictionaryValueConverter();
            int colIdx = 0;

            foreach (var col in grid.Columns)
            {
                // Skip the marker column
                if (col == markerCol)
                    continue;

                if (col is Avalonia.Controls.DataGridBoundColumn boundCol)
                {
                    string fieldName = _jaxTable.Columns[colIdx].ColumnName;

                    boundCol.Binding = new Avalonia.Data.Binding("Values")
                    {
                        Converter = converter,
                        ConverterParameter = fieldName,
                        Mode = Avalonia.Data.BindingMode.OneWay
                    };
                }
                colIdx++;
            }

            // ------------------------------------------------------------------
            // Visual appearance
            // ------------------------------------------------------------------
            grid.GridLinesVisibility = Avalonia.Controls.DataGridGridLinesVisibility.All;
            grid.BorderThickness = new Avalonia.Thickness(1);
            grid.BorderBrush = Avalonia.Media.Brushes.Gray;
            grid.HorizontalGridLinesBrush = Avalonia.Media.Brushes.LightGray;
            grid.VerticalGridLinesBrush = Avalonia.Media.Brushes.LightGray;

            // Kill the native Avalonia row-header strip
            grid.HeadersVisibility = Avalonia.Controls.DataGridHeadersVisibility.Column; // column headers only
            grid.RowHeaderWidth = 4;   // 1 is the smallest value that does not throw

            // ------------------------------------------------------------------
            // Data
            // ------------------------------------------------------------------
            grid.ItemsSource = null;
            grid.ItemsSource = rowList;

            // Show the current-row marker on whatever is selected (or the first row)
            if (rowList.Count > 0 && grid.SelectedIndex < 0)
                grid.SelectedIndex = 0;
            UpdateCurrentMarker();

            grid.InvalidateVisual();
            grid.InvalidateMeasure();
            grid.InvalidateArrange();

            // Debug
            AppIO.DebugLog("========= DataGrid Debug =========");
            AppIO.DebugLog($"ItemsSource Type: {grid.ItemsSource?.GetType().FullName}");
            AppIO.DebugLog($"Row Count in Table: {_jaxTable.Rows.Count}");
            AppIO.DebugLog($"Column Count: {_jaxTable.Columns.Count}");
            foreach (System.Data.DataColumn c in _jaxTable.Columns)
                AppIO.DebugLog($"Column: {c.ColumnName} ({c.DataType.Name})");

            AppIO.DebugLog($"END SetGridFinal");
        }



        /* ------------------------------------------------------------------------------------------*
         *
         * ------------------------------------------------------------------------------------------*/
        public override string[] JAXMethods()
        {
            return
            [
            "activatecell","addcolumn","addobject","autofit","deletecolumn","doscroll",
            "gridhittest","move","refresh","removeobject","resettodefault","setfocus","zorder"
            ];
        }


        /* ------------------------------------------------------------------------------------------*
         *
         * ------------------------------------------------------------------------------------------*/
        public override string[] JAXEvents()
        {
            return
            [
            "afterrowcolchange","beforerowcolchange","click","dblclick","deleted","errormessage","gotfocus",
            "keypress","lostfocus","middleclick","mousedown","mouseenter","mousehover","mouseleave","mousemove",
            "mouseup","mousewheel","moved","resize","rightclick","scrolled","valid","visiblechanged"
            ];
        }


        /* ------------------------------------------------------------------------------------------*
         * property data types
         * C = Character
         * N = Numeric I=Integer R=Color
         * D = Date
         * T = DateTime
         * L = Logical LY = Yes/No logical
         *
         * Attributes
         * ! Protected - can't change after initialization
         * $ Special Handling - do not auto process
         *
         * ------------------------------------------------------------------------------------------*/
        public override string[] JAXProperties()
        {
            return
            [
            "activecolumn,n!,0","activerow,n!,0","allowaddnew,l,.T.","allowautocolumnfit,n,0","allowcellselection,l,.T.",
            "allowheadersizing,l,.T.","allowrowsizing,l,.T.","anchor,n,0",
            "backcolor,R,255|255|255","baseclass,c!,grid",
            "caption,c,","class,c!,grid","classlibrary,c!,","columncount,n,0","controlcount,n,0","comment,c,",
            "deletemark,l,","dragmode,n,1",
            "enabled,l,.T.",
            "FontBold,L,false",
            "FontItalic,L,false","fontname,C,arial","FontSize,N,9",
            "FontStrikeThrough,L,false","FontUnderline,L,false","forecolor,R,0",
            "gridlinecolor,n,0","gridlinewidth,n,1","gridlines,n,3",
            "headerheight,n,19","Height,N,200","highlight,l,.T.","highlightbackcolor,R,0|120|215",
            "highlightforecolor,R,255|255|255","highlightrow,l,.T.",
            "lastcol,n!,-1","lastrow,n!,-1","left,n,0","leftcolumn,n,1",
            "mousepointer,n,0",
            "name,c,grid",
            "objects,*,",
            "parent,o!,","parentclass,c!,","partition,n,0",
            "readonly,l,","recordmark,l,.T.","recordsource,c,","recordsourcetype,n,-1","righttoleft,l,",
            "rowcolchange,n!,0","rowheight,n,18",
            "scrollbars,n,3","selecteditembackcolor,R,0|120|215","selecteditemforecolor,R,255|255|255","splitbar,l,.T.",
            "tabindex,n,1","tabstop,l,.T.","tag,c,","top,n,0","tooltiptext,c,",
            "value,,","view,n,0","visible,l,.T.",
            "width,n,200"
            ];
        }


        /* ------------------------------------------------------------------------------------------*
         * Classes used to make the grid work
         * ------------------------------------------------------------------------------------------*/
        public class SimpleDataRow : System.ComponentModel.INotifyPropertyChanged
        {
            public System.Collections.Generic.Dictionary<string, object> Values { get; } = new(System.StringComparer.OrdinalIgnoreCase);

            // Extra data that the grid never sees
            public string Tag { get; set; } = string.Empty;
            public int RowNumber { get; set; } = 0;

            private bool _deleted;
            public bool Deleted
            {
                get => _deleted;
                set
                {
                    if (_deleted == value) return;
                    _deleted = value;
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Deleted)));
                }
            }

            private bool _isCurrent;
            public bool IsCurrent
            {
                get => _isCurrent;
                set
                {
                    if (_isCurrent == value) return;
                    _isCurrent = value;
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsCurrent)));
                }
            }

            public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

            public override string ToString()
            {
                return string.Join(" | ", Values.Values);
            }
        }

        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/

        /// <summary>true → ">" else empty (current-row marker)</summary>
        public class BoolToMarkerConverter : Avalonia.Data.Converters.IValueConverter
        {
            public object? Convert(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
                => value is true ? ">" : "";

            public object? ConvertBack(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
                => throw new System.NotSupportedException();
        }



        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/

        /// <summary>true → black brush, false → null (normal background)</summary>
        public class DeletedToBrushConverter : Avalonia.Data.Converters.IValueConverter
        {
            public object? Convert(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
                => value is true ? Avalonia.Media.Brushes.Black : null;

            public object? ConvertBack(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
                => throw new System.NotSupportedException();
        }



        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        public class DictionaryValueConverter : Avalonia.Data.Converters.IValueConverter
        {
            public object? Convert(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
            {
                if (value is System.Collections.Generic.Dictionary<string, object> dict && parameter is string key)
                {
                    if (dict.TryGetValue(key, out var val))
                        return FormatForDisplay(val);
                    return null;
                }
                return FormatForDisplay(value);
            }



            /* ------------------------------------------------------------------------------------------*
             * ------------------------------------------------------------------------------------------*/
            public object? ConvertBack(object? value, System.Type targetType, object? parameter, System.Globalization.CultureInfo culture)
            {
                return value;
            }


            /* ------------------------------------------------------------------------------------------*
             * ------------------------------------------------------------------------------------------*/

            /// <summary>Display format. Booleans become T/F; everything else uses ToString.</summary>
            private static object? FormatForDisplay(object? val)
            {
                if (val is null || val == DBNull.Value)
                    return ".NULL.";
                if (val is bool b)
                    return b ? "T" : "F";
                if (val is DateOnly d)
                    return d.ToString("MM/dd/yyyy");
                if (val is DateTime t)
                    return t.ToString("MM/dd/yyyy HH:mm:ss");
                return val.ToString();
            }
        }



        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        private void OnLoadingRow(object? sender, Avalonia.Controls.DataGridRowEventArgs e)
        {
            if (e.Row is Avalonia.Controls.DataGridRow row)
            {
                _visibleRows.Add(row);
                // row.Index and row.DataContext are available
            }
        }


        /* ------------------------------------------------------------------------------------------*
         * ------------------------------------------------------------------------------------------*/
        private void OnUnloadingRow(object? sender, Avalonia.Controls.DataGridRowEventArgs e)
        {
            if (e.Row is Avalonia.Controls.DataGridRow row)
            {
                _visibleRows.RemoveWhere(r => row.Index == r.Index);
            }
        }

        /* ------------------------------------------------------------------------------------------*
         * Allows manual removal of a row using its index
         * ------------------------------------------------------------------------------------------*/
        public void RemoveRow(int index)
        {
            _visibleRows.RemoveWhere(r => r.Index == index);
        }


        /* ------------------------------------------------------------------------------------------*
         * Return the current set of visible rows.
         * ------------------------------------------------------------------------------------------*/
        public IReadOnlyCollection<Avalonia.Controls.DataGridRow> GetCurrentlyVisibleRows()
        {
            return _visibleRows;
        }



        /* ------------------------------------------------------------------------------------------*
         * Call this to get a specific visible row by index (zero indexed)
         * ------------------------------------------------------------------------------------------*/
        public Avalonia.Controls.DataGridRow? GetVisibleRows(int index)
        {
            if (index >= 0 && index < _visibleRows.Count)
                return _visibleRows.ElementAt(index);

            return null;
        }



        /* ------------------------------------------------------------------------------------------*
         * Return the count of currently visible rows
         * ------------------------------------------------------------------------------------------*/
        public int CurrentlyVisibleRowsCount()
        {
            return _visibleRows.Count;
        }
    }
}