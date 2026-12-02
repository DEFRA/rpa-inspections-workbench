using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RPA.Inspections.Workbench.Services.SheetModels
{
    public interface ICellWriter
    {
        void SetCell(string address, object value);
    }

    // Edits cell values in place through the Open XML SDK. Only the touched worksheet parts change, so the
    // template's VBA project, form controls, drawings and styles are carried through untouched.
    public sealed class MacroWorkbook : IDisposable
    {
        private readonly MemoryStream stream = new MemoryStream();
        private SpreadsheetDocument document;

        public MacroWorkbook(string templatePath)
        {
            using (var file = File.OpenRead(templatePath))
            {
                file.CopyTo(stream);
            }

            stream.Position = 0;
            document = SpreadsheetDocument.Open(stream, true);
        }

        public ICellWriter Sheet(string name)
        {
            var sheet = document.WorkbookPart.Workbook.Sheets.Elements<Sheet>().FirstOrDefault(s => s.Name == name)
                ?? throw new InvalidOperationException($"The template has no worksheet named '{name}'.");

            return new WorksheetCellWriter((WorksheetPart)document.WorkbookPart.GetPartById(sheet.Id.Value));
        }

        public void SaveTo(Stream output)
        {
            var workbookPart = document.WorkbookPart;

            // The calculation chain lists formula cells; Excel rebuilds it, and a stale one triggers a repair prompt.
            if (workbookPart.CalculationChainPart != null)
            {
                workbookPart.DeletePart(workbookPart.CalculationChainPart);
            }

            // Cached formula results in the template are stale once inputs change.
            workbookPart.Workbook.CalculationProperties ??= new CalculationProperties();
            workbookPart.Workbook.CalculationProperties.FullCalculationOnLoad = true;

            document.Dispose();
            document = null;

            var bytes = stream.ToArray();
            output.Write(bytes, 0, bytes.Length);
        }

        public void Dispose()
        {
            document?.Dispose();
            document = null;
            stream.Dispose();
        }
    }

    public sealed class WorksheetCellWriter : ICellWriter
    {
        private static readonly Regex Address = new Regex("^([A-Za-z]+)([0-9]+)$", RegexOptions.Compiled);
        private static readonly Regex InvalidXml = new Regex("[\\x00-\\x08\\x0B\\x0C\\x0E-\\x1F]", RegexOptions.Compiled);

        private readonly SheetData sheetData;
        private readonly Dictionary<uint, Row> rows;
        private uint lastRowIndex;

        public WorksheetCellWriter(WorksheetPart part)
        {
            sheetData = part.Worksheet.GetFirstChild<SheetData>();
            rows = sheetData.Elements<Row>().Where(r => r.RowIndex != null).ToDictionary(r => r.RowIndex.Value);
            lastRowIndex = rows.Count == 0 ? 0 : rows.Keys.Max();
        }

        public void SetCell(string address, object value)
        {
            var match = Address.Match(address);

            if (!match.Success)
            {
                throw new ArgumentException($"'{address}' is not a valid cell address.", nameof(address));
            }

            var column = ColumnIndex(match.Groups[1].Value);
            var cell = FindOrCreateCell(FindOrCreateRow(uint.Parse(match.Groups[2].Value)), match.Groups[1].Value.ToUpperInvariant() + match.Groups[2].Value, column);

            // Keep the cell's style; replace only its content.
            cell.RemoveAllChildren();
            cell.DataType = null;

            switch (value)
            {
                case null:
                    break;
                case string text:
                    SetText(cell, text);
                    break;
                case bool flag:
                    cell.DataType = CellValues.Boolean;
                    cell.CellValue = new CellValue(flag ? "1" : "0");
                    break;
                case DateTime date:
                    cell.CellValue = new CellValue(date.ToOADate().ToString("R", CultureInfo.InvariantCulture));
                    break;
                case double or float or decimal or byte or sbyte or short or ushort or int or uint or long or ulong:
                    cell.CellValue = new CellValue(Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;
                default:
                    SetText(cell, value.ToString());
                    break;
            }
        }

        private static void SetText(Cell cell, string text)
        {
            cell.DataType = CellValues.InlineString;
            cell.InlineString = new InlineString(new Text(InvalidXml.Replace(text, string.Empty)) { Space = SpaceProcessingModeValues.Preserve });
        }

        private Row FindOrCreateRow(uint index)
        {
            if (rows.TryGetValue(index, out var existing))
            {
                existing.Spans = null;
                return existing;
            }

            var row = new Row { RowIndex = index };

            if (index > lastRowIndex)
            {
                sheetData.Append(row);
                lastRowIndex = index;
            }
            else
            {
                sheetData.InsertBefore(row, sheetData.Elements<Row>().First(r => r.RowIndex.Value > index));
            }

            rows[index] = row;

            return row;
        }

        private static Cell FindOrCreateCell(Row row, string reference, int column)
        {
            foreach (var cell in row.Elements<Cell>())
            {
                var existing = ColumnIndex(cell.CellReference.Value.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));

                if (existing == column)
                {
                    return cell;
                }

                if (existing > column)
                {
                    var inserted = new Cell { CellReference = reference };
                    row.InsertBefore(inserted, cell);

                    return inserted;
                }
            }

            var created = new Cell { CellReference = reference };
            row.Append(created);

            return created;
        }

        private static int ColumnIndex(string letters)
        {
            var index = 0;

            foreach (var letter in letters.ToUpperInvariant())
            {
                index = index * 26 + (letter - 'A' + 1);
            }

            return index;
        }
    }
}
