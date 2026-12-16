using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RsDocGenerator
{
    internal sealed class CodeAnnotationsTopic
    {
        private const string Namespace = "JetBrains.Annotations.";
        private static readonly Dictionary<string, string> PrimitiveTypes = new Dictionary<string, string>
        {
            {"bool", "System.Boolean"}, {"byte", "System.Byte"}, {"sbyte", "System.SByte"},
            {"char", "System.Char"}, {"decimal", "System.Decimal"}, {"double", "System.Double"},
            {"float", "System.Single"}, {"int", "System.Int32"}, {"uint", "System.UInt32"},
            {"long", "System.Int64"}, {"ulong", "System.UInt64"}, {"object", "System.Object"},
            {"short", "System.Int16"}, {"ushort", "System.UInt16"}, {"string", "System.String"}
        };
        private readonly XElement[] members;
        private readonly Dictionary<string, string> anchors = new Dictionary<string, string>(StringComparer.Ordinal);

        public CodeAnnotationsTopic(XElement documentation)
        {
            members = documentation.Elements("member").ToArray();
            foreach (var type in members.Where(IsType))
            {
                var name = ((string)type.Attribute("name")).Substring(2);
                var anchor = name.Substring(Namespace.Length);
                anchors.Add(name, anchor);
                anchors.Add(anchor, anchor);
            }
        }

        public void AddTo(HelpTopic topic)
        {
            topic.Add(new XElement("show-structure", new XAttribute("depth", "2")));
            topic.Add(new XElement("p", "The ", new XElement("code", "JetBrains.Annotations"),
                " framework provides the attributes described below."));
            topic.Add(new XElement("p", "To use these attributes in your code, reference ",
                new XElement("code", "JetBrains.Annotations"), " as described in ",
                XmlHelpers.CreateHyperlink(null, "Code_Analysis__Annotations_in_Source_Code"), "."));

            var attributes = XmlHelpers.CreateChapterWithoutId("Annotation attributes");
            var helpers = XmlHelpers.CreateChapterWithoutId("Helper types");
            foreach (var type in members.Where(IsType))
            {
                var fullName = ((string)type.Attribute("name")).Substring(2);
                var name = anchors[fullName];
                var chapter = XmlHelpers.CreateChapter(name, name);
                chapter.Add(ToBlocks(ConvertNodes(type.Nodes())));
                var typeMembers = members.Where(member => (string)member.Attribute("declaring-type") == fullName).ToArray();
                if (typeMembers.Length != 0)
                {
                    var list = new XElement("list");
                    foreach (var member in typeMembers)
                    {
                        var memberName = ((string)member.Attribute("name")).Substring(fullName.Length + 1);
                        list.Add(CreateBlockContainer("li", new XNode[] {new XElement("code", memberName)}
                            .Concat(ConvertNodes(member.Nodes()))));
                    }
                    var memberChapter = XmlHelpers.CreateChapterWithoutId("Members");
                    memberChapter.Add(list);
                    chapter.Add(memberChapter);
                }
                chapter.Add(XmlHelpers.CreateInclude("AC", name, true));
                (name.EndsWith("Attribute", StringComparison.Ordinal) ? attributes : helpers).Add(chapter);
            }
            topic.Add(attributes);
            topic.Add(helpers);
            topic.Add(new XElement("seealso",
                new XElement("category", new XAttribute("ref", "1"),
                    new XElement("a", new XAttribute("instance", "rs,rdr"), new XAttribute("href", "Code_Analysis__Index.topic")),
                    XmlHelpers.CreateHyperlink(null, "Code_Analysis__Code_Annotations")),
                new XElement("category", new XAttribute("ref", "4"),
                    XmlHelpers.CreateHyperlink(null, "Code_Analysis__Annotations_in_Source_Code"),
                    XmlHelpers.CreateHyperlink(null, "Code_Analysis__String_Formatting_Methods"),
                    XmlHelpers.CreateHyperlink(null, "Code_Analysis__Value_Analysis"))));
        }

        private static bool IsType(XElement member)
        {
            return ((string)member.Attribute("name") ?? "").StartsWith("T:" + Namespace, StringComparison.Ordinal);
        }

        private IEnumerable<XNode> ConvertNodes(IEnumerable<XNode> nodes)
        {
            foreach (var node in nodes)
            {
                var element = node as XElement;
                if (element == null)
                {
                    if (node is XText) yield return new XText(Regex.Replace(((XText)node).Value, @"\s+", " "));
                    continue;
                }
                switch (element.Name.LocalName)
                {
                    case "summary":
                    case "remarks":
                    case "para":
                    case "p":
                        foreach (var block in ToBlocks(ConvertNodes(element.Nodes()))) yield return block;
                        break;
                    case "c":
                        yield return new XElement("code", element.Value);
                        break;
                    case "code":
                        var code = XmlHelpers.CreateCodeBlock(Unindent(element.Value), (string)element.Attribute("lang") ?? "C#", false);
                        if (code != null) yield return code;
                        break;
                    case "example":
                    case "examples":
                    case "syntax":
                        var title = element.Name.LocalName == "syntax" ? "Syntax" : element.Name.LocalName == "example" ? "Example" : "Examples";
                        var chapter = XmlHelpers.CreateChapterWithoutId(title);
                        chapter.Add(ToBlocks(ConvertNodes(element.Nodes())));
                        yield return chapter;
                        break;
                    case "see":
                        yield return CreateReference(element);
                        break;
                    case "seealso":
                        yield return new XElement("chapter", new XAttribute("title", "See also"),
                            new XElement("p", CreateReference(element)));
                        break;
                    case "paramref":
                    case "typeparamref":
                        yield return new XElement("code", (string)element.Attribute("name"));
                        break;
                    case "param":
                    case "typeparam":
                        foreach (var block in ToBlocks(new XNode[]
                        {
                            new XElement("code", (string)element.Attribute("name")), new XText(": ")
                        }.Concat(ConvertNodes(element.Nodes())))) yield return block;
                        break;
                    case "returns":
                    case "value":
                        foreach (var block in ToBlocks(new XNode[] {new XText("Returns: ")}
                            .Concat(ConvertNodes(element.Nodes())))) yield return block;
                        break;
                    case "list":
                        yield return CreateList(element);
                        break;
                    case "br":
                        yield return new XElement("br");
                        break;
                    case "b":
                    case "strong":
                        yield return new XElement("b", ConvertNodes(element.Nodes()));
                        break;
                    case "em":
                    case "i":
                        yield return new XElement("emphasis", ConvertNodes(element.Nodes()));
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported annotation documentation element: " + element.Name);
                }
            }
        }

        private XElement CreateReference(XElement element)
        {
            var href = (string)element.Attribute("href");
            var text = element.Value.Trim();
            if (!string.IsNullOrEmpty(href)) return new XElement("a", new XAttribute("href", href), text.Length == 0 ? href : text);
            var keyword = (string)element.Attribute("langword");
            if (keyword != null) return new XElement("code", keyword);
            var reference = (string)element.Attribute("cref") ?? "";
            if (reference.Length > 1 && reference[1] == ':') reference = reference.Substring(2);
            var signatureStart = reference.IndexOf('(');
            var target = signatureStart < 0 ? reference : reference.Substring(0, signatureStart);
            if (target.StartsWith("global::", StringComparison.Ordinal)) target = target.Substring(8);
            var match = anchors.Keys.Where(name => target == name || target.StartsWith(name + ".", StringComparison.Ordinal))
                .OrderByDescending(name => name.Length).FirstOrDefault();
            if (match != null)
                return XmlHelpers.CreateHyperlink(text.Length == 0 ? reference.Replace(Namespace, "") : text, null, anchors[match]);
            var separator = target.IndexOf('.');
            var typeName = separator < 0 ? target : target.Substring(0, separator);
            string primitiveType;
            if (PrimitiveTypes.TryGetValue(typeName, out primitiveType))
                target = primitiveType + (separator < 0 ? "" : target.Substring(separator));
            if (target.StartsWith("System.", StringComparison.Ordinal))
                return new XElement("a", new XAttribute("href", "https://learn.microsoft.com/dotnet/api/" + target.ToLowerInvariant()),
                    text.Length == 0 ? reference : text);
            return new XElement("code", text.Length == 0 ? reference : text);
        }

        private XElement CreateList(XElement element)
        {
            if ((string)element.Attribute("type") == "table")
            {
                var table = new XElement("table");
                foreach (var row in element.Elements())
                    table.Add(new XElement("tr", row.Elements().Select(cell =>
                        CreateBlockContainer("td", ConvertNodes(cell.Nodes())))));
                return table;
            }
            var list = new XElement("list");
            if ((string)element.Attribute("type") == "number") list.Add(new XAttribute("type", "decimal"));
            foreach (var item in element.Elements("item"))
            {
                var term = item.Element("term");
                var description = item.Element("description");
                var content = term == null && description == null ? ConvertNodes(item.Nodes()) :
                    (term == null ? Enumerable.Empty<XNode>() : new XNode[] {new XElement("b", ConvertNodes(term.Nodes())), new XText(": ")})
                    .Concat(description == null ? Enumerable.Empty<XNode>() : ConvertNodes(description.Nodes()));
                list.Add(CreateBlockContainer("li", content));
            }
            return list;
        }

        private static XElement CreateBlockContainer(string name, IEnumerable<XNode> nodes)
        {
            var blocks = ToBlocks(nodes).ToArray();
            var paragraph = blocks.Length == 1 ? blocks[0] as XElement : null;
            return new XElement(name, paragraph?.Name.LocalName == "p" ? (object)paragraph.Nodes() : blocks);
        }

        private static IEnumerable<XNode> ToBlocks(IEnumerable<XNode> nodes)
        {
            var paragraph = new XElement("p");
            foreach (var node in nodes)
            {
                var element = node as XElement;
                if (element != null && new[] {"p", "chapter", "code-block", "list", "table"}.Contains(element.Name.LocalName))
                {
                    if (TrimParagraph(paragraph)) yield return paragraph;
                    paragraph = new XElement("p");
                    yield return node;
                }
                else paragraph.Add(node);
            }
            if (TrimParagraph(paragraph)) yield return paragraph;
        }

        private static bool TrimParagraph(XElement paragraph)
        {
            foreach (var text in paragraph.Nodes().OfType<XText>())
                text.Value = Regex.Replace(text.Value, @"\s+", " ");
            var first = paragraph.FirstNode as XText;
            if (first != null) first.Value = first.Value.TrimStart();
            var last = paragraph.LastNode as XText;
            if (last != null) last.Value = last.Value.TrimEnd();
            return paragraph.HasElements || !string.IsNullOrWhiteSpace(paragraph.Value);
        }

        private static string Unindent(string code)
        {
            var lines = code.Replace("\r\n", "\n").Split('\n').ToList();
            while (lines.Count != 0 && string.IsNullOrWhiteSpace(lines[0])) lines.RemoveAt(0);
            while (lines.Count != 0 && string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
            var indentation = lines.Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Length - line.TrimStart().Length).DefaultIfEmpty(0).Min();
            return string.Join("\n", lines.Select(line => line.Length < indentation ? "" : line.Substring(indentation)));
        }
    }
}
