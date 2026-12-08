using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;

namespace SolutionDelta.AppCode
{
    /// <summary>
    /// Reads the forms and views of the organization, pushes the changed ones and publishes their
    /// tables, through the Dataverse connection of XrmToolBox
    /// </summary>
    public class ComponentService
    {
        private const int BatchSize = 100;
        private readonly IOrganizationService service;

        public ComponentService(IOrganizationService service)
        {
            this.service = service;
        }

        /// <summary>
        /// Reads the records of the forms and views listed and sets their state against the
        /// organization: Same, Ready, ChangedOnOrganization, Managed or NotOnOrganization
        /// </summary>
        public void ReadOrganization(IEnumerable<DeltaComponent> components)
        {
            foreach (var group in components.Where(c => c.State == DeltaState.Ready && c.RecordTable != null).GroupBy(c => c.Kind))
            {
                foreach (var batch in group.Select((c, i) => new { c, i }).GroupBy(x => x.i / BatchSize, x => x.c))
                {
                    var list = batch.ToList();
                    var records = Read(group.Key, list.Select(c => c.Id).ToArray());
                    foreach (var component in list)
                    {
                        records.TryGetValue(component.Id, out var record);
                        Apply(component, record);
                    }
                }
            }
        }

        /// <summary>
        /// Writes the columns of one component, after checking that the organization still holds
        /// what was read when the list was shown. Never throws: the result says what happened
        /// </summary>
        public string Push(DeltaComponent component)
        {
            if (!component.CanPush) return $"{component.Name}: not pushed ({component.StateText}).";

            try
            {
                var record = Read(component.Kind, new[] { component.Id }).Values.FirstOrDefault();
                if (record == null) return $"{component.Name}: not pushed, it is no longer on the organization.";
                if (record.GetAttributeValue<bool>("ismanaged")) return $"{component.Name}: not pushed, it is managed.";
                if (!ComponentXml.AreSame(PartsOf(component.Kind, record), component.OrganizationParts))
                {
                    return $"{component.Name}: not pushed, it changed on the organization since the list was read. Scan again.";
                }

                var update = new Entity(component.RecordTable, component.Id);
                foreach (var part in component.LocalParts)
                {
                    component.OrganizationParts.TryGetValue(part.Key, out var organization);
                    update[part.Key] = ComponentXml.RestoreOrganizationAttributes(part.Value, organization);
                }
                service.Update(update);
                component.OrganizationParts = new Dictionary<string, string>(component.LocalParts);
                component.State = DeltaState.Same;
                component.Pushed = true;
                component.Note = "Pushed.";
                return $"{component.Name}: pushed.";
            }
            catch (Exception error)
            {
                return $"{component.Name}: Dataverse refused it: {error.Message}";
            }
        }

        /// <summary>Publishes the tables given (logical names), so the pushed forms and views are live</summary>
        public void Publish(IEnumerable<string> tables)
        {
            var xml = BuildPublishXml(tables);
            if (xml != null) service.Execute(new PublishXmlRequest { ParameterXml = xml });
        }

        /// <summary>The ParameterXml of PublishXmlRequest for these tables, or null when there are none</summary>
        public static string BuildPublishXml(IEnumerable<string> tables)
        {
            var names = tables.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().ToLowerInvariant()).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            if (names.Count == 0) return null;

            return "<importexportxml><entities>"
                   + string.Concat(names.Select(n => "<entity>" + SecurityElement.Escape(n) + "</entity>"))
                   + "</entities></importexportxml>";
        }

        private static void Apply(DeltaComponent component, Entity record)
        {
            if (record == null)
            {
                component.State = DeltaState.NotOnOrganization;
                component.Note = "New components come with a solution import (or create them in the maker portal).";
                return;
            }

            component.Name = record.GetAttributeValue<string>("name") ?? component.Name;
            component.LogicalTable = component.Kind == ComponentKind.Form
                ? record.GetAttributeValue<string>("objecttypecode")
                : record.GetAttributeValue<string>("returnedtypecode");
            component.OrganizationParts = PartsOf(component.Kind, record);

            if (record.GetAttributeValue<bool>("ismanaged"))
            {
                component.State = DeltaState.Managed;
                component.Note = "Managed: change it in its development environment and import the solution.";
            }
            else if (ComponentXml.AreSame(component.OrganizationParts, component.LocalParts))
            {
                // The organization returns labels in the user's language only, so a change to the
                // labels of another language shows only against the base, which has them all. When
                // the base also matches the organization in its language, the change is in the others
                if (component.BaseParts != null
                    && !ComponentXml.AreSame(component.BaseParts, component.LocalParts)
                    && ComponentXml.AreSame(component.BaseParts, component.OrganizationParts))
                {
                    component.State = DeltaState.Ready;
                    component.Note = "Only labels in another language changed (the organization shows yours only).";
                }
                else
                {
                    component.State = DeltaState.Same;
                    component.Note = "The organization already holds your version.";
                }
            }
            else if (component.BaseParts != null && !ComponentXml.AreSame(component.OrganizationParts, component.BaseParts))
            {
                component.State = DeltaState.ChangedOnOrganization;
                component.Note = "Someone changed it on the organization since the base: pushing overwrites that change. Compare first.";
            }
            else
            {
                component.State = DeltaState.Ready;
                component.Note = component.BaseParts == null ? "No base version to check against: compare first." : null;
            }
        }

        private static Dictionary<string, string> PartsOf(ComponentKind kind, Entity record)
        {
            var columns = kind == ComponentKind.Form ? new[] { "formxml" } : new[] { "fetchxml", "layoutxml" };
            return columns.Where(record.Contains).ToDictionary(c => c, c => record.GetAttributeValue<string>(c));
        }

        private Dictionary<Guid, Entity> Read(ComponentKind kind, Guid[] ids)
        {
            var table = kind == ComponentKind.Form ? "systemform" : "savedquery";
            var columns = kind == ComponentKind.Form
                ? new[] { "formid", "name", "formxml", "objecttypecode", "ismanaged" }
                : new[] { "savedqueryid", "name", "fetchxml", "layoutxml", "returnedtypecode", "ismanaged" };

            var query = new QueryExpression(table) { ColumnSet = new ColumnSet(columns) };
            query.Criteria.AddCondition(table == "systemform" ? "formid" : "savedqueryid", ConditionOperator.In, ids.Cast<object>().ToArray());
            return service.RetrieveMultiple(query).Entities.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        }
    }
}
