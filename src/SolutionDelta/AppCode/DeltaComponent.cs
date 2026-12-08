using System;
using System.Collections.Generic;

namespace SolutionDelta.AppCode
{
    /// <summary>What a changed file of the solution folder is</summary>
    public enum ComponentKind
    {
        Form,
        View,
        WebResource,
        Flow,
        Other
    }

    /// <summary>What can be done with a changed component</summary>
    public enum DeltaState
    {
        /// <summary>Your file differs from the organization, which still matches the base: safe to push</summary>
        Ready,

        /// <summary>The organization changed since the base too: pushing overwrites that change</summary>
        ChangedOnOrganization,

        /// <summary>The organization already holds your version</summary>
        Same,

        /// <summary>The file changed, but not the part that is pushed (form or view XML)</summary>
        NothingToPush,

        /// <summary>The record doesn't exist on the organization: new components come with a solution import</summary>
        NotOnOrganization,

        /// <summary>The record is managed: change it in its development environment</summary>
        Managed,

        /// <summary>A web resource or a flow: pushed with another tool</summary>
        OtherTool,

        /// <summary>Not supported by this tool (table metadata, business rules, apps, deleted files...)</summary>
        Unsupported,

        /// <summary>The file can't be read as a form or a view</summary>
        Invalid
    }

    /// <summary>
    /// One changed file of the solution folder, and what the organization holds for it
    /// </summary>
    public class DeltaComponent
    {
        /// <summary>Columns of the record as in the base commit, by column name; null when the file is new</summary>
        public Dictionary<string, string> BaseParts { get; set; }

        public Guid Id { get; set; }

        public ComponentKind Kind { get; set; }

        /// <summary>Columns of the record as in your file, by column name (formxml, or fetchxml and layoutxml)</summary>
        public Dictionary<string, string> LocalParts { get; set; }

        /// <summary>Logical name of the table, from the organization; used to publish</summary>
        public string LogicalTable { get; set; }

        /// <summary>Name of the form or view on the organization</summary>
        public string Name { get; set; }

        /// <summary>Why the component has its state, shown in the list</summary>
        public string Note { get; set; }

        /// <summary>Columns of the record on the organization when it was read, by column name</summary>
        public Dictionary<string, string> OrganizationParts { get; set; }

        /// <summary>True once Push wrote it to the organization; its table is then published</summary>
        public bool Pushed { get; set; }

        /// <summary>Path of the file relative to the repository, with forward slashes</summary>
        public string RelativePath { get; set; }

        public DeltaState State { get; set; }

        /// <summary>Table folder name in the solution folder (schema name, like contoso_Findings)</summary>
        public string TableFolder { get; set; }

        /// <summary>True when Push can send this component</summary>
        public bool CanPush => State == DeltaState.Ready || State == DeltaState.ChangedOnOrganization;

        /// <summary>Dataverse table holding the component</summary>
        public string RecordTable => Kind == ComponentKind.Form ? "systemform" : Kind == ComponentKind.View ? "savedquery" : null;

        public string KindText
        {
            get
            {
                switch (Kind)
                {
                    case ComponentKind.Form: return "Form";
                    case ComponentKind.View: return "View";
                    case ComponentKind.WebResource: return "Web resource";
                    case ComponentKind.Flow: return "Cloud flow";
                    default: return "Other";
                }
            }
        }

        public string StateText
        {
            get
            {
                switch (State)
                {
                    case DeltaState.Ready: return "Ready to push";
                    case DeltaState.ChangedOnOrganization: return "Changed on the organization too";
                    case DeltaState.Same: return "Already on the organization";
                    case DeltaState.NothingToPush: return "Nothing to push";
                    case DeltaState.NotOnOrganization: return "Not on the organization";
                    case DeltaState.Managed: return "Managed";
                    case DeltaState.OtherTool: return "Use another tool";
                    case DeltaState.Invalid: return "Can't be read";
                    default: return "Not supported";
                }
            }
        }
    }
}
