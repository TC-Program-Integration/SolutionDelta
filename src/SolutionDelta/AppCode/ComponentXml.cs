using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace SolutionDelta.AppCode
{
    /// <summary>
    /// Reads forms and views from the files written by pac solution unpack, and compares the XML
    /// they hold with the columns of the records on the organization
    /// </summary>
    public static class ComponentXml
    {
        /// <summary>
        /// The columns pushed for a component, read from its file: formxml for a form, fetchxml and
        /// layoutxml for a view. Throws InvalidDataException when the file isn't one
        /// </summary>
        public static Dictionary<string, string> ReadParts(ComponentKind kind, string fileText)
        {
            var root = Parse(fileText).Root;
            switch (kind)
            {
                case ComponentKind.Form:
                    var form = root?.Element("systemform")?.Element("form")
                               ?? throw new InvalidDataException("No <systemform><form> element: not a form file.");
                    return new Dictionary<string, string> { ["formxml"] = form.ToString(SaveOptions.DisableFormatting) };

                case ComponentKind.View:
                    var view = root?.Element("savedquery") ?? throw new InvalidDataException("No <savedquery> element: not a view file.");
                    var parts = new Dictionary<string, string>();
                    foreach (var column in new[] { "fetchxml", "layoutxml" })
                    {
                        var content = view.Element(column)?.Elements().FirstOrDefault();
                        if (content != null) parts[column] = content.ToString(SaveOptions.DisableFormatting);
                    }

                    if (parts.Count == 0) throw new InvalidDataException("The view has neither fetchxml nor layoutxml.");
                    return parts;

                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only forms and views are read.");
            }
        }

        /// <summary>
        /// The id written in a form or view file ({formid} or {savedqueryid}), or Guid.Empty
        /// </summary>
        public static Guid ReadId(ComponentKind kind, string fileText)
        {
            var root = Parse(fileText).Root;
            var text = kind == ComponentKind.Form
                ? root?.Element("systemform")?.Element("formid")?.Value
                : root?.Element("savedquery")?.Element("savedqueryid")?.Value;
            return Guid.TryParse(text?.Trim(), out var id) ? id : Guid.Empty;
        }

        /// <summary>
        /// True when both texts hold the same XML, whatever the indentation, line endings and order
        /// of attributes. Texts that aren't XML are compared as text
        /// </summary>
        public static bool AreSame(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            {
                return string.IsNullOrWhiteSpace(a) && string.IsNullOrWhiteSpace(b);
            }

            var ea = TryParseElement(a);
            var eb = TryParseElement(b);
            if (ea == null || eb == null) return a == b;

            var languages = CommonLanguages(ea, eb);
            return Canonical(ea, languages).ToString(SaveOptions.DisableFormatting) == Canonical(eb, languages).ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>
        /// Both texts indented for a diff, with only the label languages both hold: the organization
        /// returns formxml in the language of the user, pac writes every language
        /// </summary>
        public static void FormatPair(string a, string b, out string formattedA, out string formattedB)
        {
            var ea = TryParseElement(a);
            var eb = TryParseElement(b);
            var languages = ea != null && eb != null ? CommonLanguages(ea, eb) : null;
            formattedA = ea == null ? a ?? string.Empty : Canonical(ea, languages).ToString(SaveOptions.None) + Environment.NewLine;
            formattedB = eb == null ? b ?? string.Empty : Canonical(eb, languages).ToString(SaveOptions.None) + Environment.NewLine;
        }

        /// <summary>True when both sets of columns hold the same XML</summary>
        public static bool AreSame(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            if (a == null || b == null) return a == null && b == null;

            var columns = a.Keys.Union(b.Keys);
            return columns.All(c => AreSame(a.TryGetValue(c, out var x) ? x : null, b.TryGetValue(c, out var y) ? y : null));
        }

        /// <summary>The XML indented for reading and diffing, attributes sorted. Text that isn't XML is returned as is</summary>
        public static string Format(string xml)
        {
            var element = TryParseElement(xml);
            if (element == null) return xml ?? string.Empty;

            return Canonical(element, null).ToString(SaveOptions.None) + Environment.NewLine;
        }

        /// <summary>
        /// The label languages (languagecode of label elements) found on both sides, or null when
        /// one side has no labels: then nothing is filtered
        /// </summary>
        private static HashSet<string> CommonLanguages(XElement a, XElement b)
        {
            var la = LabelLanguages(a);
            var lb = LabelLanguages(b);
            if (la.Count == 0 || lb.Count == 0) return null;

            la.IntersectWith(lb);
            return la;
        }

        private static HashSet<string> LabelLanguages(XElement element)
        {
            return new HashSet<string>(element.DescendantsAndSelf("label").Select(l => (string)l.Attribute("languagecode")).Where(c => c != null));
        }

        /// <summary>
        /// Attributes Dataverse stores but pac solution unpack leaves out (observed on live Dataverse environments):
        /// the table type code on a view's grid and the view id on its fetch. They are not part of
        /// a change, so comparisons ignore them
        /// </summary>
        private static readonly string[][] IgnoredAttributes =
        {
            new[] { "grid", "object" },
            new[] { "fetch", "savedqueryid" }
        };

        /// <summary>
        /// The XML to write: your XML, with the attributes pac leaves out put back from the
        /// organization's version. Dataverse refuses a layoutxml without grid/@object
        /// ("The required attribute 'object' is missing"); an import adds it, a direct update doesn't
        /// </summary>
        public static string RestoreOrganizationAttributes(string localXml, string organizationXml)
        {
            var local = TryParseElement(localXml);
            var organization = TryParseElement(organizationXml);
            if (local == null || organization == null || local.Name != organization.Name) return localXml;

            var changed = false;
            foreach (var ignored in IgnoredAttributes.Where(i => i[0] == local.Name.LocalName))
            {
                var value = organization.Attribute(ignored[1]);
                if (value != null && local.Attribute(ignored[1]) == null)
                {
                    local.SetAttributeValue(ignored[1], value.Value);
                    changed = true;
                }
            }

            return changed ? local.ToString(SaveOptions.DisableFormatting) : localXml;
        }

        private static bool IsIgnored(XElement element, XAttribute attribute)
        {
            return attribute.IsNamespaceDeclaration
                   || IgnoredAttributes.Any(i => element.Name.LocalName == i[0] && attribute.Name.LocalName == i[1]);
        }

        /// <summary>
        /// A copy without whitespace-only text, with sorted attributes, without the attributes pac
        /// leaves out, and, when languages is given, only the labels in those languages
        /// </summary>
        private static XElement Canonical(XElement element, HashSet<string> languages)
        {
            var copy = new XElement(element.Name, element.Attributes().Where(a => !IsIgnored(element, a)).OrderBy(a => a.Name.ToString(), StringComparer.Ordinal));
            foreach (var node in element.Nodes())
            {
                switch (node)
                {
                    case XElement child when languages != null && child.Name.LocalName == "label"
                                             && child.Attribute("languagecode") != null
                                             && !languages.Contains((string)child.Attribute("languagecode")):
                        break;

                    case XElement child:
                        copy.Add(Canonical(child, languages));
                        break;

                    case XText text when !string.IsNullOrWhiteSpace(text.Value):
                        copy.Add(new XText(text.Value.Trim()));
                        break;
                }
            }

            return copy;
        }

        private static XDocument Parse(string text)
        {
            // Files come from a repo: no DTD, so no external entities
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            try
            {
                using (var reader = XmlReader.Create(new StringReader(text ?? string.Empty), settings))
                {
                    return XDocument.Load(reader);
                }
            }
            catch (XmlException error)
            {
                throw new InvalidDataException("Not valid XML: " + error.Message, error);
            }
        }

        private static XElement TryParseElement(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            try
            {
                return Parse(xml).Root;
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

    }
}
