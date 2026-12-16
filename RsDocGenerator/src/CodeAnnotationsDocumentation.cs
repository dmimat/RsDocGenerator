using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp;
using JetBrains.ReSharper.Psi.CSharp.Impl;
using JetBrains.ReSharper.Psi.CSharp.Parsing;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.Tree;
using JetBrains.Text;

namespace RsDocGenerator
{
    internal static class CodeAnnotationsDocumentation
    {
        public static XElement Read(string source)
        {
            var service = (CSharpLanguageService)CSharpLanguage.Instance.LanguageServiceNotNull();
            var parser = service.CreateParser(
                new CSharpLexer(new StringBuffer(source)), Array.Empty<PreProcessingDirective>(), CSharpLanguageLevel.Latest);
            return Read(parser.ParseFile());
        }

        internal static XElement Read(IFile file)
        {
            var members = new XElement("members");
            foreach (var declaration in GetTypeDeclarations(file))
            {
                var name = declaration.CLRName;
                if (!name.StartsWith("JetBrains.Annotations.", StringComparison.Ordinal)) continue;
                var documentation = ReadComment(declaration);
                if (documentation == null) continue;
                members.Add(new XElement("member", new XAttribute("name", "T:" + name), documentation.Nodes()));
                foreach (var member in declaration.MemberDeclarations)
                {
                    var memberDocumentation = ReadComment(member as IDocCommentBlockOwner);
                    if (memberDocumentation == null) continue;
                    var constructor = member as IConstructorDeclaration;
                    var memberName = constructor == null ? member.DeclaredName : member.DeclaredName + "(" +
                        string.Join(", ", constructor.ParameterDeclarations.Select(parameter => parameter.TypeUsage.GetText())) + ")";
                    members.Add(new XElement("member", new XAttribute("name", name + "." + memberName),
                        new XAttribute("declaring-type", name),
                        memberDocumentation.Nodes()));
                }
            }
            if (!members.HasElements)
                throw new InvalidOperationException("The bundled annotations contain no documented annotation types.");
            return members;
        }

        private static IEnumerable<ICSharpTypeDeclaration> GetTypeDeclarations(ITreeNode node)
        {
            for (var child = node.FirstChild; child != null; child = child.NextSibling)
            {
                var declaration = child as ICSharpTypeDeclaration;
                if (declaration != null)
                    yield return declaration;
                else
                    foreach (var nested in GetTypeDeclarations(child))
                        yield return nested;
            }
        }

        private static XElement ReadComment(IDocCommentBlockOwner owner)
        {
            var comment = owner?.DocCommentBlock;
            if (comment == null) return null;
            var lines = comment.GetText().Replace("\r\n", "\n").Split('\n');
            var xml = string.Join("\n", lines.Select(line =>
            {
                var trimmed = line.TrimStart();
                if (!trimmed.StartsWith("///", StringComparison.Ordinal))
                    throw new InvalidOperationException("Unsupported annotation documentation comment: " + trimmed);
                return trimmed.Substring(3);
            }));
            return XElement.Parse("<documentation>" + xml + "</documentation>", LoadOptions.PreserveWhitespace);
        }
    }
}
