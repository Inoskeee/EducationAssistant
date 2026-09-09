import { Component, inject, OnInit, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { InternalApiService } from '../../core/internal-api.service';
import {
  TeacherGroupDto,
  TeacherStudentListItemDto,
  TeacherGroupAnalyticsDto,
  TeacherStudentAnalyticsDto,
  TeacherGroupLabAnalyticsDto,
  StudentLabAnalyticsDto,
  StudentComponentAnalyticsDto,
  LabWorkDto,
  DeadlineSubmissionStatus,
  TrendLabel,
  RiskLevel,
  ReviewStatus,
  SubmissionState,
  LabCompletionStatus,
} from '../../core/api.types';

interface IssueBar {
  labNumber: number;
  highPct: number;
  mediumPct: number;
  lowPct: number;
  total: number;
}

type ViewMode = 'group' | 'student';

const DEADLINE_STATUS_LABELS: Record<DeadlineSubmissionStatus, string> = {
  completed_on_time: 'Сдано полностью вовремя',
  completed_late: 'Сдано полностью с опозданием',
  partially_completed_on_time: 'Частично сдано вовремя',
  partially_completed_late: 'Частично сдано с опозданием',
  overdue_not_completed: 'Просрочено, не сдано',
  not_due_yet_not_completed: 'Срок ещё не наступил',
  no_deadline: 'Без дедлайна',
};

@Component({
  standalone: true,
  selector: 'ea-teacher-analytics',
  imports: [CommonModule, FormsModule],
  templateUrl: './teacher-analytics.component.html',
  styleUrl: './teacher-analytics.component.scss',
})
export class TeacherAnalyticsComponent implements OnInit {
  private readonly api = inject(InternalApiService);

  groups = signal<TeacherGroupDto[]>([]);
  students = signal<TeacherStudentListItemDto[]>([]);
  labs = signal<LabWorkDto[]>([]);
  groupAnalytics = signal<TeacherGroupAnalyticsDto | null>(null);
  studentAnalytics = signal<TeacherStudentAnalyticsDto | null>(null);

  loadingGroups = signal(false);
  loadingStudents = signal(false);
  loadingLabs = signal(false);
  loadingAnalytics = signal(false);

  errorGroups = signal<string | null>(null);
  errorAnalytics = signal<string | null>(null);

  selectedGroupId = signal<number | null>(null);
  selectedStudentId = signal<number | null>(null);
  selectedLabId = signal<number | null>(null);
  viewMode = signal<ViewMode>('group');
  studentSearchQuery = signal('');

  readonly selectedGroup = computed(() => {
    const id = this.selectedGroupId();
    return id != null ? this.groups().find((g) => g.groupId === id) ?? null : null;
  });

  readonly filteredStudents = computed(() => {
    const q = this.studentSearchQuery().toLowerCase().trim();
    if (!q) return this.students();
    return this.students().filter((s) => s.fullName.toLowerCase().includes(q));
  });

  ngOnInit(): void {
    this.loadGroups();
    this.loadLabs();
  }

  private loadGroups(): void {
    this.loadingGroups.set(true);
    this.errorGroups.set(null);
    this.api.getTeacherAnalyticsGroups().subscribe({
      next: (groups) => {
        this.groups.set(groups);
        this.loadingGroups.set(false);
        if (groups.length === 1) this.onGroupSelect(groups[0].groupId);
      },
      error: () => {
        this.errorGroups.set('Не удалось загрузить список групп');
        this.loadingGroups.set(false);
      },
    });
  }

  // ── Event handlers ───────────────────────────────────────────────────────

  onGroupSelect(groupId: number): void {
    if (this.selectedGroupId() === groupId) return;
    this.selectedGroupId.set(groupId);
    this.selectedStudentId.set(null);
    this.studentSearchQuery.set('');
    this.viewMode.set('group');
    this.groupAnalytics.set(null);
    this.studentAnalytics.set(null);
    this.students.set([]);
    this.loadGroupAnalytics(groupId, this.selectedLabId());
    this.loadStudents(groupId);
  }

  onLabSelect(labId: number | null): void {
    if (this.selectedLabId() === labId) return;
    this.selectedLabId.set(labId);
    this.groupAnalytics.set(null);
    this.studentAnalytics.set(null);
    const groupId = this.selectedGroupId();
    if (groupId == null) return;
    if (this.viewMode() === 'student' && this.selectedStudentId() != null) {
      this.loadStudentAnalytics(groupId, this.selectedStudentId()!, labId);
    } else {
      this.loadGroupAnalytics(groupId, labId);
    }
  }

  onViewModeChange(mode: ViewMode): void {
    this.viewMode.set(mode);
    if (mode === 'group') {
      this.selectedStudentId.set(null);
      this.studentAnalytics.set(null);
      const groupId = this.selectedGroupId();
      if (groupId != null) this.loadGroupAnalytics(groupId, this.selectedLabId());
    }
  }

  onStudentSelect(studentId: number): void {
    if (this.selectedStudentId() === studentId) return;
    this.selectedStudentId.set(studentId);
    this.viewMode.set('student');
    this.loadStudentAnalytics(this.selectedGroupId()!, studentId, this.selectedLabId());
  }

  /** Filter-bar dropdown: null = back to group, else switch to student view. */
  onStudentFilterChange(studentId: number | null): void {
    if (studentId == null) {
      this.onBackToGroup();
      return;
    }
    this.onStudentSelect(studentId);
  }

  onStudentRowClick(studentId: number): void {
    this.viewMode.set('student');
    this.onStudentSelect(studentId);
  }

  onBackToGroup(): void {
    this.viewMode.set('group');
    this.selectedStudentId.set(null);
    this.studentAnalytics.set(null);
    const groupId = this.selectedGroupId();
    if (groupId != null) this.loadGroupAnalytics(groupId, this.selectedLabId());
  }

  // ── Data loading ─────────────────────────────────────────────────────────

  private loadLabs(): void {
    this.loadingLabs.set(true);
    this.api.getLabWorks().subscribe({
      next: (labs) => { this.labs.set(labs); this.loadingLabs.set(false); },
      error: () => this.loadingLabs.set(false),
    });
  }

  private loadStudents(groupId: number): void {
    this.loadingStudents.set(true);
    this.api.getTeacherGroupStudents(groupId).subscribe({
      next: (students) => { this.students.set(students); this.loadingStudents.set(false); },
      error: () => this.loadingStudents.set(false),
    });
  }

  private loadGroupAnalytics(groupId: number, labId?: number | null): void {
    this.loadingAnalytics.set(true);
    this.errorAnalytics.set(null);
    this.api.getTeacherGroupAnalytics(groupId, labId).subscribe({
      next: (data) => { this.groupAnalytics.set(data); this.loadingAnalytics.set(false); },
      error: () => {
        this.errorAnalytics.set('Не удалось загрузить аналитику по группе');
        this.loadingAnalytics.set(false);
      },
    });
  }

  private loadStudentAnalytics(groupId: number, studentId: number, labId?: number | null): void {
    this.loadingAnalytics.set(true);
    this.errorAnalytics.set(null);
    this.api.getTeacherStudentAnalytics(groupId, studentId, labId).subscribe({
      next: (data) => { this.studentAnalytics.set(data); this.loadingAnalytics.set(false); },
      error: () => {
        this.errorAnalytics.set('Не удалось загрузить аналитику по студенту');
        this.loadingAnalytics.set(false);
      },
    });
  }

  // ── Issue bars ───────────────────────────────────────────────────────────

  getGroupIssueBars(labs: TeacherGroupLabAnalyticsDto[]): IssueBar[] {
    const visible = labs.filter((l) => l.studentsCompletedAllEnabledComponents > 0 || l.averageIssues.total > 0);
    if (visible.length === 0) return [];
    const maxTotal = Math.max(1, ...visible.map((l) => l.averageIssues.total));
    return visible.map((lab) => {
      const t = lab.averageIssues;
      const safe = t.high + t.medium + t.low || 1;
      const scale = (t.total || 0) / maxTotal;
      return {
        labNumber: lab.labNumber,
        highPct: (t.high / safe) * scale * 100,
        mediumPct: (t.medium / safe) * scale * 100,
        lowPct: (t.low / safe) * scale * 100,
        total: Math.round(t.total * 10) / 10,
      };
    });
  }

  getStudentIssueBars(labs: StudentLabAnalyticsDto[]): IssueBar[] {
    const rows = labs
      .filter((l) => l.components.some((c) => c.enabled && c.submissionState === 'completed'))
      .map((lab) => {
        const enabled = lab.components.filter((c) => c.enabled);
        const high = enabled.reduce((s, c) => s + c.issues.high, 0);
        const medium = enabled.reduce((s, c) => s + c.issues.medium, 0);
        const low = enabled.reduce((s, c) => s + c.issues.low, 0);
        return { labNumber: lab.labNumber, high, medium, low, total: high + medium + low };
      });
    if (rows.length === 0) return [];
    const maxTotal = Math.max(1, ...rows.map((r) => r.total));
    return rows.map((r) => {
      const safe = r.total || 1;
      const scale = r.total / maxTotal;
      return {
        labNumber: r.labNumber,
        highPct: (r.high / safe) * scale * 100,
        mediumPct: (r.medium / safe) * scale * 100,
        lowPct: (r.low / safe) * scale * 100,
        total: r.total,
      };
    });
  }

  // ── Helpers ──────────────────────────────────────────────────────────────

  componentLabel(comp: 'Code' | 'Report' | string): string {
    return comp === 'Code' ? 'Код' : comp === 'Report' ? 'Отчёт' : comp;
  }

  reviewStatusLabel(status: ReviewStatus | null | undefined): string {
    switch (status) {
      case 'ok': return 'Ок';
      case 'has_remarks': return 'С замечаниями';
      case 'needs_attention': return 'Нужно внимание';
      case 'critical': return 'Критично';
      default: return '—';
    }
  }

  reviewStatusClass(status: ReviewStatus | null | undefined): string {
    switch (status) {
      case 'ok': return 'rs-ok';
      case 'has_remarks': return 'rs-remarks';
      case 'needs_attention': return 'rs-attn';
      case 'critical': return 'rs-crit';
      default: return 'rs-none';
    }
  }

  submissionStateLabel(state: SubmissionState | null | undefined): string {
    switch (state) {
      case 'completed': return 'Проверено';
      case 'processing': return 'Проверяется…';
      case 'failed': return 'Ошибка';
      case 'not_started': return 'Нет сдач';
      default: return '—';
    }
  }

  labStatusLabel(status: LabCompletionStatus): string {
    switch (status) {
      case 'completed': return 'Сдано';
      case 'needs_attention': return 'Нужно внимание';
      case 'critical': return 'Критично';
      case 'in_progress': return 'В процессе';
      case 'not_started': default: return 'Не начато';
    }
  }

  trendLabelText(t: TrendLabel): string {
    return t === 'improving' ? 'улучшение'
      : t === 'worsening' ? 'ухудшение'
      : t === 'stable' ? 'стабильно'
      : 'недостаточно данных';
  }

  trendClass(t: TrendLabel): string {
    return t === 'improving' ? 'trend-up'
      : t === 'worsening' ? 'trend-down'
      : 'trend-neutral';
  }

  trendIcon(t: TrendLabel): string {
    return t === 'improving' ? '↑' : t === 'worsening' ? '↓' : '→';
  }

  riskClass(level: RiskLevel): string {
    switch (level) {
      case 'high': return 'risk-high';
      case 'medium': return 'risk-medium';
      case 'low': return 'risk-low';
      case 'ok': return 'risk-ok';
      default: return 'risk-none';
    }
  }

  riskLabel(level: RiskLevel): string {
    switch (level) {
      case 'high': return 'Высокий';
      case 'medium': return 'Средний';
      case 'low': return 'Низкий';
      case 'ok': return 'Отлично';
      case 'none': default: return '—';
    }
  }

  deltaClass(delta: number): string {
    if (Math.abs(delta) < 0.05) return 'delta-neutral';
    return delta > 0 ? 'delta-pos' : 'delta-neg';
  }

  /** For comparison metrics where lower is better (issues, criteria missing, attempts), invert. */
  deltaClassInverse(delta: number): string {
    if (Math.abs(delta) < 0.05) return 'delta-neutral';
    return delta < 0 ? 'delta-pos' : 'delta-neg';
  }

  getComponent(lab: StudentLabAnalyticsDto, name: 'Code' | 'Report'): StudentComponentAnalyticsDto | undefined {
    return lab.components.find((c) => c.component === name);
  }

  getGroupComponent(lab: TeacherGroupLabAnalyticsDto, name: 'Code' | 'Report') {
    return lab.components.find((c) => c.component === name);
  }

  criteriaTotal(c: { met: number; partial: number; missing: number; unknown: number } | undefined): number {
    if (!c) return 0;
    return c.met + c.partial + c.missing + c.unknown;
  }

  getSelectedStudentName(): string {
    const id = this.selectedStudentId();
    if (id == null) return '';
    return this.students().find((s) => s.studentId === id)?.fullName ?? '';
  }

  getSelectedLabTitle(): string {
    const id = this.selectedLabId();
    if (id == null) return '';
    const lab = this.labs().find((l) => l.id === id);
    return lab ? `ЛР${lab.number}: ${lab.title}` : '';
  }

  deadlineStatusLabel(status: DeadlineSubmissionStatus): string {
    return DEADLINE_STATUS_LABELS[status] ?? status;
  }

  deadlineStatusClass(status: DeadlineSubmissionStatus): string {
    switch (status) {
      case 'completed_on_time': return 'dl-status-ok';
      case 'completed_late': return 'dl-status-late';
      case 'partially_completed_on_time': return 'dl-status-partial-ok';
      case 'partially_completed_late': return 'dl-status-partial-late';
      case 'overdue_not_completed': return 'dl-status-overdue';
      case 'not_due_yet_not_completed': return 'dl-status-pending';
      case 'no_deadline': return 'dl-status-none';
      default: return '';
    }
  }

  formatDate(iso?: string | null): string {
    if (!iso) return '—';
    return new Date(iso).toLocaleDateString('ru-RU', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  pct(rate: number): string {
    return `${Math.round(rate * 100)}%`;
  }
}
