using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Abstractions;

public interface ILaboratoryWorkRepository
{
    Task<LaboratoryWork?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<LaboratoryWork?> GetByIdWithAssignmentFileAsync(int id, CancellationToken ct = default);

    /// <summary>Loads with tracking + StreamAssignments + AssignmentFile. For update operations.</summary>
    Task<LaboratoryWork?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default);

    /// <summary>Loads a single lab with stream details for the teacher edit form.</summary>
    Task<LaboratoryWork?> GetByIdForTeacherAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<LaboratoryWork>> GetAllActiveAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LaboratoryWork>> GetAllActiveByStreamAsync(int streamId, CancellationToken ct = default);
    Task<IReadOnlyList<LaboratoryWork>> GetAllForTeacherAsync(CancellationToken ct = default);
    Task<bool> IsStreamAssignedAsync(int labId, int streamId, CancellationToken ct = default);
    Task<int> GetNextNumberAsync(CancellationToken ct = default);
    void Add(LaboratoryWork lab);
    void AddStreamAssignment(LaboratoryWorkStreamAssignment assignment);
    void AddAssignmentFile(LaboratoryWorkAssignmentFile file);
    void RemoveStreamAssignments(IEnumerable<LaboratoryWorkStreamAssignment> assignments);
}
