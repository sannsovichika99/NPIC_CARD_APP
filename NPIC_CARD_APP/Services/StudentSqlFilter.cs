using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>A computed column the SQL filter offers besides the list's own columns (HasPhoto, Paid, Printed…).</summary>
    public sealed class SqlFilterColumn
    {
        public SqlFilterColumn(string name, Type type, string description, Func<Student, object> value)
        {
            Name = name;
            Type = type;
            Description = description;
            Value = value;
        }

        public string Name { get; private set; }
        public Type Type { get; private set; }
        public string Description { get; private set; }
        public Func<Student, object> Value { get; private set; }
    }

    /// <summary>A column as the SQL filter sees it: its name, kind (text / number / date / yes/no) and a value from the data.</summary>
    public sealed class SqlFilterColumnInfo
    {
        public string Name { get; internal set; }
        public string Kind { get; internal set; }
        public string Sample { get; internal set; }        // first non-empty value of the data ("" for computed columns)
        public string Description { get; internal set; }   // computed columns only
        public bool Computed { get; internal set; }

        /// <summary>The name as it is typed in SQL: [NPIC-ID] needs brackets, gen_no does not.</summary>
        public string SqlName { get { return StudentSqlFilter.QuoteIfNeeded(Name); } }
    }

    /// <summary>The SQL filter text is not valid, or does not fit the data (unknown column, text compared with a number…).</summary>
    public sealed class SqlFilterException : Exception
    {
        public SqlFilterException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Filters and sorts a student list in memory with a SQL condition, so a user can write
    /// <c>gender = 'F' AND gen_no &gt;= 15 ORDER BY name_en</c> instead of clicking filters. Nothing is sent to a database.
    /// <para>The text is the part after WHERE, optionally followed by ORDER BY; a whole
    /// <c>SELECT [TOP n] * FROM students WHERE … ORDER BY …</c> (or <c>… LIMIT n</c>) works too, and everything up to WHERE
    /// is ignored. Each column of the data becomes a SQL column; a column whose values are all numbers is a number
    /// (<c>gen_no &gt; 10</c> compares numbers, not text), a column of dates is a date (<c>dob &gt;= '2005-01-31'</c>). The
    /// computed yes/no columns of the caller (<see cref="SqlFilterColumn"/>) and <c>RowNo</c> (position in the list) are
    /// added.</para>
    /// <para>It runs on <see cref="DataView.RowFilter"/> (ADO.NET expression syntax: = &lt;&gt; &lt; &gt; AND OR NOT LIKE IN, LEN,
    /// ISNULL, IIF, SUBSTRING, TRIM, CONVERT), with the usual T-SQL / MySQL forms translated first: != , BETWEEN … AND …,
    /// IS [NOT] NULL (also true for empty text), NOT LIKE, NOT IN, UPPER / LOWER (comparisons ignore case anyway), LENGTH,
    /// = 1 / = 0 on yes/no columns, comments. Column names may be written with or without brackets, and the old names
    /// (StudentId, NameKh…) find the student columns.</para>
    /// <para>Student tags (<see cref="StudentTags"/>): <c>Tags</c> is the student's tags as text ("Paid; Card given", empty =
    /// none, so <c>Tags IS NULL</c> = no tag), and <c>HasTag('Paid')</c> is true when the student carries that tag: the
    /// whole tag, case ignored ('Paid' does not find "Unpaid"). The tags file is read only when the query uses them.</para>
    /// <para>ORDER BY FIELD(column, 'a', 'b', …) sorts by the place of the value in the list (as MySQL's FIELD); FIELD(column)
    /// alone takes the list of <c>column IN ( … )</c> in the condition, so an ID list shows the students in its own order.</para>
    /// </summary>
    public static class StudentSqlFilter
    {
        /// <summary>1-based position of the record in the list, before the filter.</summary>
        public const string RowNo = "RowNo";

        /// <summary>The student's tags as text: "Paid; Card given" ("" = none).</summary>
        public const string TagsColumn = "Tags";

        private const string IndexColumn = "\u0001row";   // hidden: which source record a table row is
        private const string TagKeyColumn = "\u0001tags"; // hidden: ";Paid;Card given;", what HasTag('…') searches
        private const char Hidden = '\u0001';             // stands in for the characters of literals while searching the text

        private const string Operand = @"(?:\[[^\]]*\]|'[^']*'|#[^#]*#|-?\d+(?:\.\d+)?|(?>[\p{L}_][\p{L}\p{M}\p{N}_]*))";
        private const string ColumnRef = @"(?:\[[^\]]*\]|(?>[\p{L}_][\p{L}\p{M}\p{N}_]*))";

        private static readonly Regex LiteralOrComment = new Regex(@"'(?:[^']|'')*'?|\[[^\]]*\]?|--[^\r\n]*|/\*.*?(?:\*/|$)",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);
        private static readonly Regex LiteralPattern = new Regex(@"'(?:[^']|'')*'?|\[[^\]]*\]?|#[^#\r\n]*#", RegexOptions.CultureInvariant);
        private static readonly Regex SelectHead = new Regex(@"^\s*SELECT\s+(?:DISTINCT\s+)?(?:TOP\s*\(?\s*(?<top>\d+)\s*\)?)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex WhereWord = new Regex(@"\bWHERE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LeadingWhere = new Regex(@"^\s*WHERE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex OrderByWord = new Regex(@"\bORDER\s+BY\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft);
        private static readonly Regex FirstOrderBy = new Regex(@"\bORDER\s+BY\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LimitAtEnd = new Regex(@"\bLIMIT\s+(\d+)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Unsupported = new Regex(
            @"\b(GROUP\s+BY|HAVING|JOIN|UNION|INSERT|UPDATE|DELETE|DROP|ALTER|CREATE|TRUNCATE|EXEC|EXECUTE)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex PlainName = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);
        private static readonly Regex Identifier = new Regex(@"(?<![\p{L}\p{M}\p{N}_.])(?<id>(?>[\p{L}_][\p{L}\p{M}\p{N}_]*))(?!\s*\()",
            RegexOptions.CultureInvariant);
        private static readonly Regex NotEqual = new Regex(@"!=|==", RegexOptions.CultureInvariant);
        private static readonly Regex CaseFunction = new Regex(@"\b(?:UPPER|LOWER|UCASE|LCASE)\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LengthFunction = new Regex(@"\b(?:LENGTH|CHAR_LENGTH|LEN)\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Between = new Regex(
            @"(?<x>" + Operand + @")\s+(?<not>NOT\s+)?BETWEEN\s+(?<a>" + Operand + @")\s+AND\s+(?<b>" + Operand + ")",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex IsNull = new Regex(@"(?<x>" + Operand + @")\s+IS\s+(?<not>NOT\s+)?NULL\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Like = new Regex(@"(?<x>" + ColumnRef + @")\s+(?<not>NOT\s+)?LIKE\s+(?<p>'[^']*')",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex NotIn = new Regex(@"(?<x>" + Operand + @")\s+NOT\s+IN\s*(?<list>\([^()]*\))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex BoolNumber = new Regex(@"(?<x>" + ColumnRef + @")\s*(?<op>=|<>)\s*(?<v>[01])(?![\d.])",
            RegexOptions.CultureInvariant);
        private static readonly Regex SortPart = new Regex(@"^\s*(?<c>" + ColumnRef + @")\s*(?<dir>ASC|DESC)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>ORDER BY FIELD(column, 'a', 'b', …) or FIELD(column) (= the order of column IN ( … ) in the condition).</summary>
        private static readonly Regex FieldSort = new Regex(
            @"^\s*FIELD\s*\(\s*(?<c>" + ColumnRef + @")\s*(?:,(?<list>.*))?\)\s*(?<dir>ASC|DESC)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        /// <summary>column IN ( … ) of the condition (searched in the masked text), for ORDER BY FIELD(column).</summary>
        private static readonly Regex InCondition = new Regex(
            @"(?<x>" + ColumnRef + @")\s+(?<not>NOT\s+)?IN\s*\((?<list>[^()]*)\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>HasTag('Paid') or HAS_TAG('Paid'), searched in the masked text (the inside of 'quotes' hidden).</summary>
        private static readonly Regex HasTagCall = new Regex(@"(?<![\p{L}\p{M}\p{N}_])HAS_?TAG\s*\(\s*(?<t>'[^']*')\s*\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex HasTagName = new Regex(@"(?<![\p{L}\p{M}\p{N}_])HAS_?TAG\s*\(",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AND", "OR", "NOT", "LIKE", "IN", "IS", "NULL", "TRUE", "FALSE", "BETWEEN", "ASC", "DESC"
        };

        /// <summary>Columns whose values are codes, never numbers to compare: kept as text even when every value is digits.</summary>
        private static readonly Regex CodeColumn = new Regex(@"(^|[\s_\-])(id|code|phone|tel|mobile)$|phone|tel",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private sealed class Query
        {
            public string Where = "", OrderBy = "";
            public int Top = -1;
        }

        private sealed class Field
        {
            public string Name;
            public Type Type;
            public string[] Values;              // list columns: the text of each record
            public SqlFilterColumn Computed;     // computed columns: how to get the value
        }

        // ===================== Public =====================

        /// <summary>
        /// The records of <paramref name="source"/> that <paramref name="sql"/> keeps, in its ORDER BY order (else the list
        /// order). Throws <see cref="SqlFilterException"/> with a readable message when the text is wrong.
        /// </summary>
        public static List<Student> Apply(string sql, IList<Student> source, IList<SqlFilterColumn> computed)
        {
            Query q = Parse(sql);
            var result = new List<Student>();
            if (source == null || source.Count == 0) return result;

            DataTable table = BuildTable(source, computed, q.Where + " " + q.OrderBy);
            string where = PrepareCondition(q.Where, table);
            string sort = PrepareSort(q.OrderBy, q.Where, table);
            try
            {
                using (var view = new DataView(table, where, sort, DataViewRowState.CurrentRows))
                {
                    foreach (DataRowView row in view)
                    {
                        if (q.Top >= 0 && result.Count >= q.Top) break;
                        result.Add(source[(int)row.Row[0]]);
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidExpressionException || ex is IndexOutOfRangeException || ex is ArgumentException ||
                                       ex is FormatException || ex is InvalidCastException || ex is OverflowException)
            {
                throw new SqlFilterException(Explain(ex.Message), ex);
            }
            return result;
        }

        /// <summary>The columns a filter of <paramref name="source"/> can use: the list's own, then RowNo and the computed ones.</summary>
        public static List<SqlFilterColumnInfo> DescribeColumns(IList<Student> source, IList<SqlFilterColumn> computed)
        {
            var list = new List<SqlFilterColumnInfo>();
            foreach (Field f in ListFields(source ?? new List<Student>()))
                list.Add(new SqlFilterColumnInfo
                {
                    Name = f.Name, Kind = KindOf(f.Type), Sample = f.Values.FirstOrDefault(v => v.Length > 0) ?? ""
                });
            if (!list.Any(c => c.Name.Equals(RowNo, StringComparison.OrdinalIgnoreCase)))
                list.Add(new SqlFilterColumnInfo
                {
                    Name = RowNo, Kind = KindOf(typeof(int)), Sample = "", Computed = true,
                    Description = "Position of the record in the list (1, 2, 3…)"
                });
            if (!list.Any(c => c.Name.Equals(TagsColumn, StringComparison.OrdinalIgnoreCase)))
                list.Add(new SqlFilterColumnInfo
                {
                    Name = TagsColumn, Kind = KindOf(typeof(string)), Sample = "", Computed = true,
                    Description = "The student's tags (IS NULL = no tag); HasTag('Paid') = has the tag Paid"
                });
            foreach (SqlFilterColumn c in computed ?? new SqlFilterColumn[0])
                if (!list.Any(x => x.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)))
                    list.Add(new SqlFilterColumnInfo { Name = c.Name, Kind = KindOf(c.Type), Sample = "", Computed = true, Description = c.Description });
            return list;
        }

        /// <summary>[NPIC-ID] for a name SQL cannot take bare (a '-', a space, Khmer letters…), the name itself otherwise.</summary>
        public static string QuoteIfNeeded(string name)
        {
            return PlainName.IsMatch(name ?? "") ? name : "[" + (name ?? "").Replace("]", "\\]") + "]";
        }

        /// <summary>'text' as a SQL text literal (quotes doubled).</summary>
        public static string Literal(string text)
        {
            return "'" + (text ?? "").Replace("'", "''") + "'";
        }

        /// <summary>"text", "number", "date" or "yes/no".</summary>
        public static string KindOf(Type type)
        {
            if (type == typeof(bool)) return "yes/no";
            if (type == typeof(DateTime)) return "date";
            if (type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double)) return "number";
            return "text";
        }

        // ===================== Text of the query =====================

        /// <summary>Splits the text into the condition, ORDER BY and TOP / LIMIT; refuses what a filter cannot do.</summary>
        private static Query Parse(string sql)
        {
            string text = StripComments(sql ?? "").Trim();
            while (text.EndsWith(";", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1).TrimEnd();
            var q = new Query();
            if (text.Length == 0) return q;

            string masked = Mask(text);
            if (masked.IndexOf(';') >= 0) throw new SqlFilterException("Write one filter only: remove the ';' in the middle.");
            Match bad = Unsupported.Match(masked);
            if (bad.Success)
                throw new SqlFilterException(string.Format(CultureInfo.InvariantCulture,
                    "{0} cannot be used here: the filter only chooses and sorts the records of this data (WHERE … ORDER BY …).",
                    bad.Value.ToUpperInvariant()));

            Match limit = LimitAtEnd.Match(masked);
            if (limit.Success)
            {
                q.Top = ParseCount(limit.Groups[1].Value);
                text = text.Substring(0, limit.Index).TrimEnd();
                masked = Mask(text);
            }

            Match select = SelectHead.Match(masked);
            if (select.Success)
            {
                if (select.Groups["top"].Success) q.Top = ParseCount(select.Groups["top"].Value);
                Match where = WhereWord.Match(masked);
                Match order = FirstOrderBy.Match(masked);
                int start = where.Success ? where.Index + where.Length : order.Success ? order.Index : text.Length;
                text = text.Substring(start);
                masked = Mask(text);
            }
            else
            {
                Match where = LeadingWhere.Match(masked);
                if (where.Success)
                {
                    text = text.Substring(where.Length);
                    masked = Mask(text);
                }
            }

            Match orderBy = OrderByWord.Match(masked);
            if (orderBy.Success)
            {
                q.OrderBy = text.Substring(orderBy.Index + orderBy.Length).Trim();
                text = text.Substring(0, orderBy.Index);
                if (q.OrderBy.Length == 0) throw new SqlFilterException("ORDER BY needs a column, e.g.  ORDER BY name_en  or  ORDER BY gen_no DESC");
            }
            q.Where = text.Trim();
            return q;
        }

        private static int ParseCount(string digits)
        {
            int n;
            return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : int.MaxValue;
        }

        /// <summary>-- line and /* block */ comments become a space; text in quotes or brackets is kept as it is.</summary>
        private static string StripComments(string sql)
        {
            return LiteralOrComment.Replace(sql, m => m.Value.StartsWith("--", StringComparison.Ordinal) ||
                                                       m.Value.StartsWith("/*", StringComparison.Ordinal) ? " " : m.Value);
        }

        /// <summary>The text with the inside of every 'literal', [name] and #date# hidden, so searches only see the SQL around them.</summary>
        private static string Mask(string text)
        {
            char[] chars = text.ToCharArray();
            foreach (Match m in LiteralPattern.Matches(text))
                for (int i = m.Index + 1; i < m.Index + m.Length - 1; i++) chars[i] = Hidden;
            return new string(chars);
        }

        /// <summary>Replaces the matches of <paramref name="pattern"/> outside literals; <c>part</c> gives a group's original text.</summary>
        private static string Rewrite(string text, Regex pattern, Func<Match, Func<string, string>, string> replace)
        {
            string masked = Mask(text);
            var sb = new StringBuilder(text.Length + 16);
            int last = 0;
            foreach (Match m in pattern.Matches(masked))
            {
                Match current = m;
                Func<string, string> part = name =>
                {
                    Group g = current.Groups[name];
                    return g.Success ? text.Substring(g.Index, g.Length) : "";
                };
                sb.Append(text, last, m.Index - last);
                sb.Append(replace(m, part));
                last = m.Index + m.Length;
            }
            sb.Append(text, last, text.Length - last);
            return sb.ToString();
        }

        /// <summary>Column names in the form ADO.NET reads, then the T-SQL / MySQL forms it lacks.</summary>
        private static string PrepareCondition(string where, DataTable table)
        {
            if (string.IsNullOrWhiteSpace(where)) return "";
            string text = Names(where, table);
            text = Rewrite(text, NotEqual, (m, part) => m.Value == "!=" ? "<>" : "=");
            text = Rewrite(text, CaseFunction, (m, part) => "(");
            text = Rewrite(text, LengthFunction, (m, part) => "LEN(");
            text = Rewrite(text, Between, (m, part) => part("not").Length > 0
                ? "(" + part("x") + " < " + part("a") + " OR " + part("x") + " > " + part("b") + ")"
                : "(" + part("x") + " >= " + part("a") + " AND " + part("x") + " <= " + part("b") + ")");
            text = Rewrite(text, IsNull, (m, part) =>
                "(ISNULL(CONVERT(" + part("x") + ", 'System.String'), '') " + (part("not").Length > 0 ? "<>" : "=") + " '')");
            text = Rewrite(text, NotIn, (m, part) => "NOT (" + part("x") + " IN " + part("list") + ")");
            text = Rewrite(text, Like, (m, part) =>
            {
                string column = part("x");
                if (Keywords.Contains(column)) return m.Value;
                DataColumn c = Find(table, column);
                string left = c != null && c.DataType == typeof(string) ? column : "CONVERT(" + column + ", 'System.String')";
                string like = left + " LIKE " + part("p");
                return part("not").Length > 0 ? "NOT (" + like + ")" : like;
            });
            text = Rewrite(text, BoolNumber, (m, part) =>
            {
                DataColumn c = Find(table, part("x"));
                if (c == null || c.DataType != typeof(bool)) return m.Value;
                return part("x") + " " + part("op") + " " + (part("v") == "1" ? "true" : "false");
            });
            text = Rewrite(text, HasTagCall, (m, part) => HasTagCondition(part("t")));
            return text;
        }

        /// <summary>
        /// HasTag('Paid') → <c>([\u0001tags] LIKE '%;Paid;%')</c>: the hidden column holds ";Paid;Card given;", so only a whole
        /// tag matches. The tag is cleaned as the tags file stores it; LIKE's wildcards in it (* % [ ]) are escaped.
        /// </summary>
        private static string HasTagCondition(string quoted)
        {
            string inner = quoted.Length >= 2 ? quoted.Substring(1, quoted.Length - 2).Replace("''", "'") : "";
            string tag = StudentTags.Clean(inner);
            if (tag == null) throw new SqlFilterException("HasTag needs the name of a tag, e.g.  HasTag('Paid')");
            var pattern = new StringBuilder();
            foreach (char ch in tag)
            {
                if (ch == '*' || ch == '%' || ch == '[' || ch == ']') pattern.Append('[').Append(ch).Append(']');
                else if (ch == '\'') pattern.Append("''");
                else pattern.Append(ch);
            }
            return "([" + TagKeyColumn + "] LIKE '%;" + pattern + ";%')";
        }

        /// <summary>
        /// ORDER BY a, b DESC → the DataView sort "a, [b] DESC". FIELD(column, 'x', 'y', …) sorts by the place of the value in
        /// that list (MySQL's FIELD); FIELD(column) takes the list of <c>column IN ( … )</c> in <paramref name="where"/>, so
        /// <c>[NPIC-ID] IN ('NPIC26177','NPIC26176') ORDER BY FIELD([NPIC-ID])</c> keeps the students in the order of the IDs.
        /// Values not in the list come after the listed ones. FIELD adds a hidden number column to <paramref name="table"/>.
        /// </summary>
        private static string PrepareSort(string orderBy, string where, DataTable table)
        {
            if (string.IsNullOrWhiteSpace(orderBy)) return "";
            string text = Names(orderBy, table);
            var parts = new List<string>();
            foreach (string piece in SplitTopLevel(text))
            {
                string masked = Mask(piece);
                Match field = FieldSort.Match(masked);
                if (field.Success)
                {
                    parts.Add(FieldSortColumn(piece, field, where, table) +
                              (field.Groups["dir"].Success ? " " + field.Groups["dir"].Value.ToUpperInvariant() : ""));
                    continue;
                }
                Match m = SortPart.Match(masked);
                if (!m.Success)
                    throw new SqlFilterException(string.Format(CultureInfo.InvariantCulture,
                        "ORDER BY takes column names, each with ASC or DESC, e.g.  ORDER BY faculty, name_en DESC  (not “{0}”).",
                        piece.Trim()));
                string column = piece.Substring(m.Groups["c"].Index, m.Groups["c"].Length);
                if (Find(table, column) == null)
                    throw new SqlFilterException(string.Format(CultureInfo.InvariantCulture, "ORDER BY: there is no column {0}.", column));
                parts.Add(column + (m.Groups["dir"].Success ? " " + m.Groups["dir"].Value.ToUpperInvariant() : ""));
            }
            return string.Join(", ", parts);
        }

        /// <summary>The parts of <paramref name="text"/> between commas that are outside 'literals' and ( brackets ).</summary>
        private static List<string> SplitTopLevel(string text)
        {
            string masked = Mask(text);
            var parts = new List<string>();
            int start = 0, depth = 0;
            for (int i = 0; i <= masked.Length; i++)
            {
                if (i < masked.Length)
                {
                    char ch = masked[i];
                    if (ch == '(') depth++;
                    else if (ch == ')' && depth > 0) depth--;
                    if (ch != ',' || depth > 0) continue;
                }
                parts.Add(text.Substring(start, i - start));
                start = i + 1;
            }
            return parts;
        }

        /// <summary>
        /// ORDER BY FIELD(column, …): a hidden column holding, for each row, the place (1, 2, 3…) of its value in the list
        /// (int.MaxValue when it is not there); returns its name as the sort takes it.
        /// </summary>
        private static string FieldSortColumn(string piece, Match field, string where, DataTable table)
        {
            string column = piece.Substring(field.Groups["c"].Index, field.Groups["c"].Length);
            DataColumn source = Find(table, column);
            if (source == null)
                throw new SqlFilterException(string.Format(CultureInfo.InvariantCulture, "ORDER BY FIELD: there is no column {0}.", column));

            List<string> values;
            if (field.Groups["list"].Success)
                values = ListValues(piece.Substring(field.Groups["list"].Index, field.Groups["list"].Length));
            else
            {
                values = ConditionList(where, source, table);
                if (values == null)
                    throw new SqlFilterException(string.Format(CultureInfo.InvariantCulture,
                        "ORDER BY FIELD({0}) sorts by the list of  {0} IN ( … )  in the condition, and there is none. " +
                        "Add one (ID list…, Ctrl+Shift+I), or give the values:  ORDER BY FIELD({0}, 'NPIC26177', 'NPIC26176')", column));
            }

            var place = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string v in values)
            {
                string key = SortKey(v, source.DataType);
                if (key != null && !place.ContainsKey(key)) place.Add(key, place.Count + 1);
            }

            string name = "\u0001sort" + table.Columns.Count.ToString(CultureInfo.InvariantCulture);
            var hidden = table.Columns.Add(name, typeof(int));
            foreach (DataRow row in table.Rows)
            {
                object value = row[source];
                int at;
                string key = value == null || value == DBNull.Value ? null : SortKey(value, source.DataType);
                row[hidden] = key != null && place.TryGetValue(key, out at) ? at : int.MaxValue;
            }
            return "[" + name + "]";
        }

        /// <summary>The values of the first <c>column IN ( … )</c> (not NOT IN) of the condition, or null when it has none.</summary>
        private static List<string> ConditionList(string where, DataColumn column, DataTable table)
        {
            if (string.IsNullOrWhiteSpace(where)) return null;
            string text = Names(where, table);
            foreach (Match m in InCondition.Matches(Mask(text)))
            {
                if (m.Groups["not"].Success) continue;
                if (Regex.IsMatch(text.Substring(0, m.Index), @"\bNOT\s*\(?\s*$", RegexOptions.IgnoreCase)) continue;
                if (Find(table, text.Substring(m.Groups["x"].Index, m.Groups["x"].Length)) != column) continue;
                return ListValues(text.Substring(m.Groups["list"].Index, m.Groups["list"].Length));
            }
            return null;
        }

        /// <summary>'a', 15, #2005-01-31# → a, 15, 2005-01-31.</summary>
        private static List<string> ListValues(string list)
        {
            var values = new List<string>();
            foreach (string part in SplitTopLevel(list))
            {
                string v = part.Trim();
                if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'') v = v.Substring(1, v.Length - 2).Replace("''", "'");
                else if (v.Length >= 2 && v[0] == '#' && v[v.Length - 1] == '#') v = v.Substring(1, v.Length - 2);
                if (v.Trim().Length > 0) values.Add(v.Trim());
            }
            return values;
        }

        /// <summary>A value as FIELD compares it: text as it is (case ignored), numbers and dates by value; null = cannot be one.</summary>
        private static string SortKey(object value, Type type)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            if (type == typeof(long) || type == typeof(decimal) || type == typeof(int) || type == typeof(double))
            {
                decimal d;
                return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d)
                    ? d.ToString("G29", CultureInfo.InvariantCulture) : null;
            }
            if (type == typeof(DateTime))
            {
                DateTime t;
                if (value is DateTime) t = (DateTime)value;
                else if (!KhmerText.TryParseDate(text, out t)) return null;
                return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
            if (type == typeof(bool))
            {
                if (text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase)) return "true";
                if (text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase)) return "false";
                return null;
            }
            return text;
        }

        /// <summary>
        /// Puts brackets around the column names that need them (NPIC-ID, Khmer names…) and turns the other names of a
        /// student column (StudentId, NPIC_ID, NameKh…) into the column of this data.
        /// </summary>
        private static string Names(string text, DataTable table)
        {
            IEnumerable<string> special = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName)
                .Where(n => n != IndexColumn && n != TagKeyColumn && !PlainName.IsMatch(n)).OrderByDescending(n => n.Length);
            foreach (string name in special)
            {
                var bare = new Regex(@"(?<![\p{L}\p{M}\p{N}_\-])" + Regex.Escape(name) + @"(?![\p{L}\p{M}\p{N}_\-])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                text = Rewrite(text, bare, (m, part) => QuoteIfNeeded(name));
            }
            return Rewrite(text, Identifier, (m, part) =>
            {
                string id = part("id");
                if (Keywords.Contains(id) || table.Columns.Contains(id)) return id;
                string column = StudentColumns.Find(id);
                return column != null && table.Columns.Contains(column) ? QuoteIfNeeded(column) : id;
            });
        }

        /// <summary>The column a name in the query stands for ([NPIC-ID] or gen_no), or null.</summary>
        private static DataColumn Find(DataTable table, string reference)
        {
            string name = (reference ?? "").Trim();
            if (name.StartsWith("[", StringComparison.Ordinal) && name.EndsWith("]", StringComparison.Ordinal))
                name = name.Substring(1, name.Length - 2).Replace("\\]", "]");
            return table.Columns.Contains(name) ? table.Columns[name] : null;
        }

        /// <summary>The ADO.NET message with a hint for the usual mistakes.</summary>
        private static string Explain(string message)
        {
            string hint = "";
            if (HasTagName.IsMatch(message) || message.IndexOf("undefined function", StringComparison.OrdinalIgnoreCase) >= 0)
                hint = "HasTag takes one tag in 'quotes', e.g.  HasTag('Paid')  or  NOT HasTag('Paid'). Tags IS NULL = no tag.";
            else if (message.IndexOf("Cannot find column", StringComparison.OrdinalIgnoreCase) >= 0)
                hint = "Check the spelling, or double-click a name in the column list. Names with '-' or spaces go in [brackets], text values in 'quotes'.";
            else if (message.IndexOf("System.Boolean", StringComparison.OrdinalIgnoreCase) >= 0)
                hint = "Yes/no columns (HasPhoto, Paid, Printed…) take true or false, e.g.  HasPhoto = true";
            else if (message.IndexOf("operation on", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     message.IndexOf("Cannot convert", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     message.IndexOf("not a valid", StringComparison.OrdinalIgnoreCase) >= 0)
                hint = "A number column takes numbers (gen_no >= 15), a date column a date in quotes (dob >= '2005-01-31').";
            else if (message.IndexOf("Like", StringComparison.OrdinalIgnoreCase) >= 0)
                hint = "LIKE takes % only at the start or the end: 'A%' starts with A, '%A' ends with A, '%A%' contains A.";
            return hint.Length == 0 ? message : message + "\n" + hint;
        }

        // ===================== Data =====================

        /// <summary>
        /// One row per record: the hidden index, every list column (typed), RowNo and the computed columns the query names
        /// (a computed column may read the disk, such as HasPhoto, so the unused ones are left out).
        /// </summary>
        private static DataTable BuildTable(IList<Student> source, IList<SqlFilterColumn> computed, string queryText)
        {
            var table = new DataTable("students") { Locale = CultureInfo.InvariantCulture, CaseSensitive = false };
            var fields = new List<Field>();
            table.Columns.Add(IndexColumn, typeof(int));
            foreach (Field f in ListFields(source))
            {
                table.Columns.Add(f.Name, f.Type);
                fields.Add(f);
            }
            if (!table.Columns.Contains(RowNo))
            {
                table.Columns.Add(RowNo, typeof(int));
                fields.Add(new Field { Name = RowNo, Type = typeof(int) });
            }
            foreach (SqlFilterColumn c in computed ?? new SqlFilterColumn[0])
            {
                if (table.Columns.Contains(c.Name) || !Mentions(queryText, c.Name)) continue;
                table.Columns.Add(c.Name, c.Type);
                fields.Add(new Field { Name = c.Name, Type = c.Type, Computed = c });
            }
            foreach (SqlFilterColumn c in TagColumns(table, queryText))
            {
                table.Columns.Add(c.Name, c.Type);
                fields.Add(new Field { Name = c.Name, Type = c.Type, Computed = c });
            }

            table.BeginLoadData();
            for (int i = 0; i < source.Count; i++)
            {
                var row = new object[fields.Count + 1];
                row[0] = i;
                for (int f = 0; f < fields.Count; f++)
                {
                    Field field = fields[f];
                    if (field.Computed != null) row[f + 1] = field.Computed.Value(source[i]) ?? DBNull.Value;
                    else if (field.Values == null) row[f + 1] = i + 1;   // RowNo
                    else row[f + 1] = Typed(field.Values[i], field.Type);
                }
                table.Rows.Add(row);
            }
            table.EndLoadData();
            return table;
        }

        /// <summary>
        /// Tags (when the query names it and the list has no Tags column of its own) and the hidden column HasTag('…') searches
        /// (when the query calls it), from the tags file of the workspace, read once here. None when the query uses neither.
        /// </summary>
        private static List<SqlFilterColumn> TagColumns(DataTable table, string queryText)
        {
            var columns = new List<SqlFilterColumn>();
            bool text = !table.Columns.Contains(TagsColumn) && Mentions(queryText, TagsColumn);
            bool key = HasTagName.IsMatch(Mask(StripComments(queryText ?? "")));
            if (!text && !key) return columns;

            Dictionary<string, StudentTagEntry> tags;
            try
            {
                tags = StudentTags.Load();
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                throw new SqlFilterException("The student tags could not be read: " + ex.Message, ex);
            }
            Func<Student, List<string>> of = s =>
            {
                StudentTagEntry e;
                return tags.TryGetValue((s.StudentId ?? "").Trim(), out e) && e.Tags != null ? e.Tags : null;
            };
            if (text)
                columns.Add(new SqlFilterColumn(TagsColumn, typeof(string), "", s =>
                {
                    List<string> t = of(s);
                    return t == null ? "" : string.Join("; ", t);
                }));
            if (key)
                columns.Add(new SqlFilterColumn(TagKeyColumn, typeof(string), "", s =>
                {
                    List<string> t = of(s);
                    return t == null || t.Count == 0 ? "" : ";" + string.Join(";", t) + ";";
                }));
            return columns;
        }

        /// <summary>The list's columns (as Insert field shows them, then the student columns that have values) and their types.</summary>
        private static List<Field> ListFields(IList<Student> source)
        {
            var names = new List<string>(PdfFieldContext.FieldsOf(source));
            foreach (string column in StudentColumns.All)
                if (!names.Contains(column, StringComparer.OrdinalIgnoreCase) &&
                    !names.Any(n => StudentColumns.Find(n) == column) &&
                    source.Any(s => !string.IsNullOrEmpty(PdfFieldContext.FieldOf(s, column))))
                    names.Add(column);

            var fields = new List<Field>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { IndexColumn };
            foreach (string name in names)
            {
                string n = (name ?? "").Trim();
                if (n.Length == 0 || !seen.Add(n)) continue;
                string[] values = source.Select(s => (PdfFieldContext.FieldOf(s, n) ?? "").Trim()).ToArray();
                fields.Add(new Field { Name = n, Values = values, Type = Infer(n, values) });
            }
            return fields;
        }

        /// <summary>Date when every value is a date, number when every value is a number (no leading 0), text otherwise.</summary>
        private static Type Infer(string name, string[] values)
        {
            if (StudentColumns.Find(name) == StudentColumns.StudentId || CodeColumn.IsMatch(name)) return typeof(string);
            bool any = false, isLong = true, isDecimal = true, isDate = true;
            foreach (string v in values)
            {
                if (v.Length == 0) continue;
                any = true;
                long l;
                decimal d;
                DateTime t;
                bool leadingZero = LeadingZero(v);
                if (isLong && (leadingZero || !long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out l))) isLong = false;
                if (isDecimal && (leadingZero || !decimal.TryParse(v, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out d))) isDecimal = false;
                if (isDate && !KhmerText.TryParseDate(v, out t)) isDate = false;
                if (!isLong && !isDecimal && !isDate) break;
            }
            if (!any) return typeof(string);
            if (isDate) return typeof(DateTime);
            if (isLong) return typeof(long);
            return isDecimal ? typeof(decimal) : typeof(string);
        }

        private static bool LeadingZero(string v)
        {
            int i = v.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
            return v.Length > i + 1 && v[i] == '0' && char.IsDigit(v[i + 1]);
        }

        private static object Typed(string value, Type type)
        {
            if (type == typeof(string)) return value;
            if (value.Length == 0) return DBNull.Value;
            if (type == typeof(long)) return long.Parse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            if (type == typeof(decimal))
                return decimal.Parse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            DateTime d;
            return type == typeof(DateTime) && KhmerText.TryParseDate(value, out d) ? (object)d : DBNull.Value;
        }

        private static bool Mentions(string text, string name)
        {
            return Regex.IsMatch(text ?? "", @"(?<![\p{L}\p{M}\p{N}_])" + Regex.Escape(name) + @"(?![\p{L}\p{M}\p{N}_])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
