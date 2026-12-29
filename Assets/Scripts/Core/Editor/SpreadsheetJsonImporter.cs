using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    public sealed class SpreadsheetJsonImporterWindow : EditorWindow
    {
        [SerializeField] private string workbookPath;
        [SerializeField] private string outputPath = "Assets/Resources/Data";
        [SerializeField] private string[] sheetOptions = Array.Empty<string>();
        [SerializeField] private int selection;

        [MenuItem("Tools/Data/Import Excel to JSON")]
        private static void Open()
        {
            GetWindow<SpreadsheetJsonImporterWindow>("Excel to JSON");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("第 1 列填欄位名稱，第 2 列填型別，第 3 列填說明。資料從第 4 列開始。Google Sheets 請先下載成 .xlsx。", MessageType.Info);
            EditorGUILayout.LabelField("Excel", string.IsNullOrEmpty(workbookPath) ? "尚未選擇" : Path.GetFileName(workbookPath));
            if (GUILayout.Button("選擇 Excel 檔案"))
                Run(ChooseWorkbook);

            outputPath = EditorGUILayout.TextField("輸出目錄", outputPath);
            using (new EditorGUI.DisabledScope(sheetOptions.Length == 0))
            {
                if (sheetOptions.Length > 0)
                    selection = EditorGUILayout.Popup("工作表", selection, sheetOptions);
                if (GUILayout.Button("匯出同名 JSON"))
                    Run(Export);
            }
        }

        private void ChooseWorkbook()
        {
            var path = EditorUtility.OpenFilePanel("選擇 Excel 檔案", "", "xlsx");
            if (string.IsNullOrEmpty(path))
                return;

            var sheets = SpreadsheetJsonImporter.ListSheets(path);
            workbookPath = path;
            sheetOptions = new[] { "全部工作表" }.Concat(sheets).ToArray();
            selection = 0;
        }

        private void Export()
        {
            var assets = Path.GetFullPath(Application.dataPath);
            var project = Path.GetDirectoryName(assets);
            var destination = Path.GetFullPath(Path.Combine(project, outputPath.Trim()));
            var comparison = Application.platform == RuntimePlatform.WindowsEditor
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!string.Equals(destination, assets, comparison) &&
                !destination.StartsWith(assets + Path.DirectorySeparatorChar, comparison))
                throw new InvalidDataException("輸出目錄必須在專案的 Assets 內。");

            var exports = SpreadsheetJsonImporter.ConvertWorkbook(workbookPath, selection == 0 ? null : sheetOptions[selection]);
            var files = exports.ToDictionary(item => Path.Combine(destination, item.Key + ".json"), item => item.Value);
            var existing = files.Keys.Where(File.Exists).Select(Path.GetFileName).ToArray();
            if (existing.Length > 0 && !EditorUtility.DisplayDialog("覆蓋既有 JSON", string.Join("\n", existing), "覆蓋", "取消"))
                return;

            SpreadsheetJsonImporter.WriteFiles(files);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("匯出完成", string.Join("\n", files.Keys.Select(Path.GetFileName)), "確定");
        }

        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Excel 匯入失敗", ex.Message, "確定");
            }
        }
    }

    internal static class SpreadsheetJsonImporter
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace DocumentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly Regex Identifier = new Regex(@"^[\p{L}_][\p{L}\p{Nd}_]*$");
        private static readonly Regex WeightPair = new Regex(@"^([0-9]+)\.([0-9]+)$");
        private static readonly Regex ColumnAddress = new Regex(@"^[A-Z]+");

        internal static string[] ListSheets(string path)
        {
            using (var archive = OpenWorkbook(path))
                return Sheets(archive).Select(sheet => (string)sheet.Attribute("name")).ToArray();
        }

        internal static Dictionary<string, string> ConvertWorkbook(string path, string selectedSheet)
        {
            using (var archive = OpenWorkbook(path))
            {
                var relationships = LoadXml(archive, "xl/_rels/workbook.xml.rels")
                    .Root.Elements(PackageRelationships + "Relationship").ToArray();
                var shared = Array.Empty<string>();
                var sharedRelationship = relationships.FirstOrDefault(relationship =>
                    ((string)relationship.Attribute("Type") ?? "").EndsWith("/sharedStrings", StringComparison.Ordinal));
                if (sharedRelationship != null)
                    shared = LoadXml(archive, TargetPath(sharedRelationship)).Root.Elements(Spreadsheet + "si")
                        .Select(ReadText).ToArray();

                var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sheet in Sheets(archive))
                {
                    var name = (string)sheet.Attribute("name");
                    if (selectedSheet != null && name != selectedSheet)
                        continue;
                    if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith(".", StringComparison.Ordinal) ||
                        name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new InvalidDataException($"工作表名稱無法當作檔名：{name}");

                    var id = (string)sheet.Attribute(DocumentRelationships + "id");
                    var relationship = relationships.SingleOrDefault(item => (string)item.Attribute("Id") == id);
                    if (relationship == null || !((string)relationship.Attribute("Type") ?? "").EndsWith("/worksheet", StringComparison.Ordinal))
                        throw new InvalidDataException($"無法讀取工作表「{name}」。");

                    var rows = LoadXml(archive, TargetPath(relationship)).Root
                        .Element(Spreadsheet + "sheetData")?.Elements(Spreadsheet + "row").ToArray() ?? Array.Empty<XElement>();
                    var items = ConvertSheet(name, rows, shared);
                    result.Add(name, new JObject { ["items"] = items }.ToString(Formatting.Indented) + "\n");
                }

                if (result.Count == 0)
                    throw new InvalidDataException("找不到要匯出的工作表。");
                return result;
            }
        }

        private static JArray ConvertSheet(string name, XElement[] rows, string[] shared)
        {
            var row1 = ReadRow(rows.FirstOrDefault(row => (int?)row.Attribute("r") == 1), shared);
            var row2 = ReadRow(rows.FirstOrDefault(row => (int?)row.Attribute("r") == 2), shared);
            var fields = new Dictionary<string, (string Name, string Type)>();
            var fieldNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var column in row1.Keys.Union(row2.Keys))
            {
                row1.TryGetValue(column, out var field);
                row2.TryGetValue(column, out var type);
                field = field?.Trim();
                type = type?.Trim();
                if (type == "ignore")
                    continue;
                if (string.IsNullOrEmpty(field) || !Identifier.IsMatch(field) || !fieldNames.Add(field))
                    throw new InvalidDataException($"{name}!{column}1：欄位名稱無效或重複（{field}）。");
                if (!SupportedType(type))
                    throw new InvalidDataException($"{name}!{column}2：缺少型別或不支援「{type}」。");
                fields.Add(column, (field, type));
            }
            if (fields.Count == 0)
                throw new InvalidDataException($"{name}：找不到可匯出的欄位。");

            var items = new JArray();
            foreach (var row in rows.Where(row => (int?)row.Attribute("r") >= 4))
            {
                var rowNumber = (int)row.Attribute("r");
                var item = new JObject();
                foreach (var cell in ReadRow(row, shared))
                {
                    if (!fields.TryGetValue(cell.Key, out var field))
                    {
                        if (!row2.TryGetValue(cell.Key, out var type) || type.Trim() != "ignore")
                            throw new InvalidDataException($"{name}!{cell.Key}{rowNumber}：這一欄沒有欄名或型別。");
                        continue;
                    }
                    try
                    {
                        item.Add(field.Name, ConvertValue(name, field.Name, field.Type, cell.Value));
                    }
                    catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is JsonException)
                    {
                        throw new InvalidDataException($"{name}!{cell.Key}{rowNumber}：{field.Name} 的值「{cell.Value}」不符合 {field.Type}。", ex);
                    }
                }
                if (item.HasValues)
                    items.Add(item);
            }
            return items;
        }

        private static bool SupportedType(string type)
        {
            if (type == "Vector2Int")
                return true;
            if (type != null && type.EndsWith("[]", StringComparison.Ordinal))
                type = type.Substring(0, type.Length - 2);
            return type == "string" || type == "int" || type == "float" || type == "bool" || type == "enum";
        }

        private static JToken ConvertValue(string sheet, string field, string type, string value)
        {
            if (sheet == "MapLevelStructureSetting" && field == "roomProportion" && type == "float[]")
            {
                var weights = new JArray();
                var ids = new HashSet<int>();
                foreach (var part in value.Split(','))
                {
                    var match = WeightPair.Match(part.Trim());
                    if (!match.Success)
                        throw new FormatException();
                    var id = int.Parse(match.Groups[1].Value, Invariant);
                    var weight = ParseFloat("0." + match.Groups[2].Value);
                    if (id <= 0 || weight <= 0 || !ids.Add(id))
                        throw new FormatException();
                    weights.Add(new JObject { ["roomId"] = id, ["weight"] = weight });
                }
                return weights;
            }

            if (type == "Vector2Int")
            {
                var parts = ArrayParts(value);
                if (parts.Length != 2)
                    throw new FormatException();
                return new JObject { ["x"] = Scalar("int", parts[0]), ["y"] = Scalar("int", parts[1]) };
            }

            if (type.EndsWith("[]", StringComparison.Ordinal))
            {
                var elementType = type.Substring(0, type.Length - 2);
                return new JArray(ArrayParts(value).Select(part => Scalar(elementType, part)));
            }

            return Scalar(type, value);
        }

        private static string[] ArrayParts(string value)
        {
            var text = value.Trim();
            if (text.StartsWith("[", StringComparison.Ordinal))
                return JArray.Parse(text).Select(item => item is JValue scalar && scalar.Value != null
                    ? Convert.ToString(scalar.Value, Invariant)
                    : throw new FormatException()).ToArray();
            if (text.StartsWith("{", StringComparison.Ordinal) && text.EndsWith("}", StringComparison.Ordinal))
                text = text.Substring(1, text.Length - 2).Trim();
            return text.Length == 0 ? Array.Empty<string>() : text.Split(',').Select(part => part.Trim()).ToArray();
        }

        private static JValue Scalar(string type, string value)
        {
            switch (type)
            {
                case "string": return new JValue(value);
                case "enum":
                    if (!Identifier.IsMatch(value.Trim())) throw new FormatException();
                    return new JValue(value.Trim());
                case "int": return new JValue(int.Parse(value, NumberStyles.Integer, Invariant));
                case "float": return new JValue(ParseFloat(value));
                case "bool":
                    if (value.Trim() == "1") return new JValue(true);
                    if (value.Trim() == "0") return new JValue(false);
                    return new JValue(bool.Parse(value));
                default: throw new FormatException();
            }
        }

        private static float ParseFloat(string text)
        {
            var value = float.Parse(text, NumberStyles.Float, Invariant);
            if (float.IsInfinity(value) || float.IsNaN(value))
                throw new FormatException();
            return value;
        }

        private static Dictionary<string, string> ReadRow(XElement row, string[] shared)
        {
            var cells = new Dictionary<string, string>();
            if (row == null)
                return cells;

            foreach (var cell in row.Elements(Spreadsheet + "c"))
            {
                var address = (string)cell.Attribute("r") ?? "";
                var type = (string)cell.Attribute("t");
                var value = (string)cell.Element(Spreadsheet + "v");
                if (type == "e" || (cell.Element(Spreadsheet + "f") != null && value == null))
                    throw new InvalidDataException($"{address}：公式包含錯誤或沒有儲存計算結果。");
                if (type == "s")
                {
                    if (!int.TryParse(value, NumberStyles.None, Invariant, out var index) || index >= shared.Length)
                        throw new InvalidDataException($"{address}：無法讀取儲存格文字。");
                    value = shared[index];
                }
                else if (type == "inlineStr")
                {
                    value = ReadText(cell.Element(Spreadsheet + "is"));
                }
                else if ((type == null || type == "n") &&
                    decimal.TryParse(value, NumberStyles.Float, Invariant, out var number) &&
                    number == decimal.Truncate(number))
                {
                    // Excel exports whole numeric cells as values such as 1.0.
                    value = number.ToString("0", Invariant);
                }
                if (!string.IsNullOrWhiteSpace(value))
                    cells.Add(ColumnAddress.Match(address).Value, value);
            }
            return cells;
        }

        private static string ReadText(XElement element)
        {
            if (element == null)
                return "";
            return string.Concat(element.Elements(Spreadsheet + "t").Concat(
                element.Elements(Spreadsheet + "r").SelectMany(run => run.Elements(Spreadsheet + "t")))
                .Select(text => text.Value));
        }

        private static ZipArchive OpenWorkbook(string path)
        {
            return new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), ZipArchiveMode.Read);
        }

        private static IEnumerable<XElement> Sheets(ZipArchive archive)
        {
            return LoadXml(archive, "xl/workbook.xml").Root.Element(Spreadsheet + "sheets").Elements(Spreadsheet + "sheet");
        }

        private static XDocument LoadXml(ZipArchive archive, string path)
        {
            var entry = archive.GetEntry(path) ?? throw new InvalidDataException($"Excel 檔案缺少 {path}。");
            using (var stream = entry.Open())
                return XDocument.Load(stream);
        }

        private static string TargetPath(XElement relationship)
        {
            var target = (string)relationship.Attribute("Target");
            var baseUri = new Uri("https://workbook.invalid/xl/workbook.xml");
            if ((string)relationship.Attribute("TargetMode") == "External" ||
                !Uri.TryCreate(baseUri, target, out var uri) || uri.Host != baseUri.Host)
                throw new InvalidDataException("Excel 工作表包含無法讀取的連結。");
            return Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        }

        internal static void WriteFiles(Dictionary<string, string> files)
        {
            var staged = new List<(string Path, string Temp, string Backup, bool Replaced)>();
            var completed = false;
            try
            {
                foreach (var file in files)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file.Key));
                    var temp = file.Key + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    var backup = File.Exists(file.Key) ? temp + ".backup" : null;
                    staged.Add((file.Key, temp, backup, false));
                    File.WriteAllText(temp, file.Value, new UTF8Encoding(false));
                }
                for (var i = 0; i < staged.Count; i++)
                {
                    var entry = staged[i];
                    if (entry.Backup == null)
                        File.Move(entry.Temp, entry.Path);
                    else
                        File.Replace(entry.Temp, entry.Path, entry.Backup);
                    staged[i] = (entry.Path, entry.Temp, entry.Backup, true);
                }
                completed = true;
            }
            catch
            {
                foreach (var entry in staged.Where(item => item.Replaced).Reverse())
                {
                    if (entry.Backup == null)
                        File.Delete(entry.Path);
                    else
                        File.Replace(entry.Backup, entry.Path, null);
                }
                throw;
            }
            finally
            {
                foreach (var entry in staged)
                {
                    File.Delete(entry.Temp);
                    if (entry.Backup != null && completed)
                        File.Delete(entry.Backup);
                }
            }
        }
    }
}
