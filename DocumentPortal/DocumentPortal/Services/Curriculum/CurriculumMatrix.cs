using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Models.Curriculum;

namespace DocumentPortal.Services.Curriculum
{
    // ---------------------------------------------------------------------------------------------------------------
    // Content of a template as the matrix editor sees it (also the unsaved state posted for "Check the plan").
    // A row groups the lines of one subject or position (one line per curricular component); a cell is a line on a
    // grade. Grades are identified by their number, components by their id (0 = line without component).
    // ---------------------------------------------------------------------------------------------------------------

    public sealed class EditorDocument
    {
        public int TemplateId { get; set; }
        public string RowVersion { get; set; } = string.Empty;
        public List<byte> Grades { get; set; } = new();
        /// <summary>Components shown as columns, in order (0 = lines without component).</summary>
        public List<int> Components { get; set; } = new();
        /// <summary>Areas of the plan, in order (rows without area come last).</summary>
        public List<int> Areas { get; set; } = new();
        public List<EditorRow> Rows { get; set; } = new();
        public List<EditorReference> References { get; set; } = new();
    }

    public sealed class EditorRow
    {
        /// <summary>Row number in the template; negative for a row added in the editor and not saved yet.</summary>
        public int Key { get; set; }
        public int? AreaId { get; set; }
        public int? StandardSubjectId { get; set; }
        public int? SubjectId { get; set; }
        public string? Label { get; set; }
        public string? PositionCode { get; set; }
        public int? ActivityTypeId { get; set; }
        public CurriculumRequirement Requirement { get; set; } = CurriculumRequirement.Mandatory;
        public string? Notes { get; set; }
        public int Order { get; set; }
        /// <summary>Teacher group of the row (read only in the editor: it comes from the predefined plans).</summary>
        public string? TeacherGroup { get; set; }
        public List<EditorCell> Cells { get; set; } = new();
    }

    public sealed class EditorCell
    {
        public int ComponentId { get; set; }
        public byte Grade { get; set; }
        public CurriculumValueKind Kind { get; set; } = CurriculumValueKind.Fixed;
        public bool NotApplicable { get; set; }
        public decimal? Weekly { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public short? Annual { get; set; }
        public CurriculumRequirement? Requirement { get; set; }
        public string? Notes { get; set; }
        public string? MethodNotes { get; set; }
        public List<EditorActivity> Activities { get; set; } = new();
    }

    public sealed class EditorActivity
    {
        public int ActivityTypeId { get; set; }
        public decimal Weekly { get; set; }
    }

    /// <summary>Reference total of the source document: a grade, a component of a grade or an area of a grade.</summary>
    public sealed class EditorReference
    {
        public byte Grade { get; set; }
        public int? ComponentId { get; set; }
        public int? AreaId { get; set; }
        public decimal? Weekly { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public string? Notes { get; set; }
    }

    /// <summary>Changes of one save: only the rows that changed, the lists only when they changed.</summary>
    public sealed class EditorChanges
    {
        public string RowVersion { get; set; } = string.Empty;
        public List<EditorRow> Rows { get; set; } = new();
        public List<int> DeletedRows { get; set; } = new();
        /// <summary>New order and area of rows that only moved.</summary>
        public List<EditorRowPosition> Positions { get; set; } = new();
        public List<byte>? Grades { get; set; }
        public List<int>? Components { get; set; }
        public List<int>? Areas { get; set; }
        public List<EditorReference>? References { get; set; }
    }

    public sealed class EditorRowPosition
    {
        public int Key { get; set; }
        public int? AreaId { get; set; }
        public int Order { get; set; }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Totals. Weekly hours only: a fixed value counts as itself, an interval by its minimum and its maximum, an annual
    // volume only in the annual totals (never converted to weekly hours). Cells that do not apply count nothing.
    // The distribution on activity types is checked against the cell, never added to it.
    // ---------------------------------------------------------------------------------------------------------------

    public sealed class MatrixTotal
    {
        public decimal Min { get; set; }
        public decimal Max { get; set; }
        public int Annual { get; set; }
        /// <summary>Rows with hours in this scope.</summary>
        public int Subjects { get; set; }
        /// <summary>Fixed weekly hours not distributed on activity types.</summary>
        public decimal Undistributed { get; set; }
        public bool IsFixed => Min == Max;
    }

    public enum ReferenceStatus
    {
        Ok,
        Incomplete,
        Exceeded
    }

    public sealed record ReferenceComparison(ReferenceStatus Status, decimal DiffMin, decimal DiffMax);

    public static class CurriculumMatrix
    {
        /// <summary>Weekly interval of a cell (null when it counts nothing).</summary>
        public static (decimal Min, decimal Max)? Weekly(EditorCell c)
        {
            if (c.NotApplicable) return null;
            return c.Kind switch
            {
                CurriculumValueKind.Fixed => c.Weekly == null ? null : (c.Weekly.Value, c.Weekly.Value),
                CurriculumValueKind.Range => c.Min == null && c.Max == null ? null : (c.Min ?? c.Max!.Value, c.Max ?? c.Min!.Value),
                _ => null
            };
        }

        public static bool HasHours(EditorCell c)
        {
            var w = Weekly(c);
            return w != null && w.Value.Max > 0 || !c.NotApplicable && c.Kind == CurriculumValueKind.Annual && c.Annual > 0;
        }

        /// <summary>Fixed weekly hours of the cell not distributed on activities (0 when the cell is not fixed).</summary>
        public static decimal Undistributed(EditorCell c)
        {
            if (c.NotApplicable || c.Kind != CurriculumValueKind.Fixed || c.Weekly is not > 0) return 0m;
            return Math.Max(0m, c.Weekly.Value - c.Activities.Sum(a => a.Weekly));
        }

        /// <summary>Total of the cells matching the filter (rows counted once).</summary>
        public static MatrixTotal Total(IEnumerable<EditorRow> rows, Func<EditorCell, bool> cells)
        {
            var total = new MatrixTotal();
            foreach (var row in rows)
            {
                var counted = false;
                foreach (var c in row.Cells.Where(cells))
                {
                    var w = Weekly(c);
                    if (w != null)
                    {
                        total.Min += w.Value.Min;
                        total.Max += w.Value.Max;
                    }
                    if (!c.NotApplicable && c.Kind == CurriculumValueKind.Annual && c.Annual != null) total.Annual += c.Annual.Value;
                    total.Undistributed += Undistributed(c);
                    if (HasHours(c)) counted = true;
                }
                if (counted) total.Subjects++;
            }
            return total;
        }

        public static MatrixTotal Grade(EditorDocument d, byte grade) => Total(d.Rows, c => c.Grade == grade);

        public static MatrixTotal Component(EditorDocument d, byte grade, int componentId) =>
            Total(d.Rows, c => c.Grade == grade && c.ComponentId == componentId);

        public static MatrixTotal Area(EditorDocument d, int? areaId, byte grade, int? componentId = null) =>
            Total(d.Rows.Where(r => r.AreaId == areaId), c => c.Grade == grade && (componentId == null || c.ComponentId == componentId));

        /// <summary>Total of the scope of a reference (an area, possibly limited to one component).</summary>
        public static MatrixTotal ForReference(EditorDocument d, EditorReference r) =>
            r.AreaId != null ? Area(d, r.AreaId, r.Grade, r.ComponentId)
            : r.ComponentId != null ? Component(d, r.Grade, r.ComponentId.Value)
            : Grade(d, r.Grade);

        /// <summary>
        /// Compares a total with a reference: exceeded (red) when the total can only be above it, incomplete (orange)
        /// when it can only be below it, ok (green) when it lies within it. An interval total that only partly lies within
        /// the reference is incomplete when it starts below it, otherwise exceeded.
        /// </summary>
        public static ReferenceComparison? Compare(MatrixTotal total, EditorReference r)
        {
            var low = r.Weekly ?? r.Min ?? r.Max;
            var high = r.Weekly ?? r.Max ?? r.Min;
            if (low == null || high == null) return null;
            ReferenceStatus status;
            if (total.Min > high) status = ReferenceStatus.Exceeded;
            else if (total.Max < low) status = ReferenceStatus.Incomplete;
            else if (total.Min >= low && total.Max <= high) status = ReferenceStatus.Ok;
            else status = total.Min < low ? ReferenceStatus.Incomplete : ReferenceStatus.Exceeded;
            return new ReferenceComparison(status, total.Min - low.Value, total.Max - high.Value);
        }
    }
}
