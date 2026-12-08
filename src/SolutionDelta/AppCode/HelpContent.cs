namespace SolutionDelta.AppCode
{
    /// <summary>Text of the Help window</summary>
    public static class HelpContent
    {
        public const string Text = @"SOLUTION DELTA

Pushes the forms and views you changed in a pac-unpacked solution folder (pac solution clone /
sync) to a development or test environment, without importing the whole solution.

HOW TO WORK
1. pac solution sync, then commit: that commit is the base.
2. Edit forms (src/Entities/<table>/FormXml/...) and views (src/Entities/<table>/SavedQueries/...).
3. Choose repo folder... (once per environment), then Scan for changes (F5).
4. Compare with org... (or double-click a row) to see your change against the organization.
5. Tick the rows and click Push ticked. Their tables are published once, at the end.
6. pac solution sync again and commit: it becomes the new base.

STATES
Ready to push                    Your file differs; the organization still holds the base version.
Changed on the organization too  Someone changed it since the base. Not ticked: compare first,
                                 pushing overwrites their change.
Already on the organization      Nothing to do.
Nothing to push                  Only details pac writes around the form or view XML changed.
Not on the organization          New forms and views come with a solution import.
Managed                          Change it in its development environment.
Use another tool                 Web resources: Web Resources Manager. Cloud flows: Flows as Code.
Not supported                    Table and column metadata, option sets, business rules, business
                                 process flows, apps and deleted files: maker portal or import.

WHAT IS PUSHED
Forms: the formxml column (the <form> element of the file).
Views: the fetchxml and layoutxml columns.

SAFETY
- Pushes only to environments you said are development or test (asked once per address);
  environments labelled PROD in XrmToolBox are refused. Settings > Forget environment answers.
- Before each push the record is read again: if it changed since the scan, it is skipped.
- Never creates or deletes anything. Managed records are never changed.
- Files are read with DTD processing off. Paths from git stay inside the repository.

BASE
Compare against git commit: any git revision (HEAD, a tag like last-sync, a commit). HEAD is the
last commit and the default. Files changed in the working tree or in commits after it are listed.
";
    }
}
