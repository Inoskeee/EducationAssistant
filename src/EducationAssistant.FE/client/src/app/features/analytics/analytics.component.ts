import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { InternalApiService } from '../../core/internal-api.service';
import { AuthService } from '../../core/auth.service';
import { TeacherAnalyticsComponent } from './teacher-analytics.component';
import {
  LabCompletionStatus,
  ReviewStatus,
  StudentAnalyticsDto,
  StudentComponentAnalyticsDto,
  StudentLabAnalyticsDto,
  SubmissionState,
  TrendLabel,
} from '../../core/api.types';

interface IssueBar {
  labNumber: number;
  highPct: number;
  mediumPct: number;
  lowPct: number;
  total: number;
}

@Component({
  standalone: true,
  selector: 'ea-analytics',
  imports: [CommonModule, TeacherAnalyticsComponent],
  templateUrl: './analytics.component.html',
  styleUrl: './analytics.component.scss',
})
export class AnalyticsComponent implements OnInit {
  private readonly api = inject(InternalApiService);
  private readonly auth = inject(AuthService);

  readonly isTeacher = this.auth.isTeacher();

  analytics = signal<StudentAnalyticsDto | null>(null);
  loading = signal(false);
  error = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.getMyAnalytics().subscribe({
      next: (data) => {
        this.analytics.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Не удалось загрузить данные аналитики');
        this.loading.set(false);
      },
    });
  }

  // ── Issue bars (per lab, sums of enabled components) ──────────────────────

  getIssueBars(labs: StudentLabAnalyticsDto[]): IssueBar[] {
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

  // ── Per-component status chips ────────────────────────────────────────────

  getComponent(lab: StudentLabAnalyticsDto, name: 'Code' | 'Report'): StudentComponentAnalyticsDto | undefined {
    return lab.components.find((c) => c.component === name);
  }

  // ── Status / label helpers ────────────────────────────────────────────────

  componentLabel(comp: 'Code' | 'Report' | string): string {
    return comp === 'Code' ? 'Код' : comp === 'Report' ? 'Отчёт' : comp;
  }

  submissionStateLabel(state: SubmissionState): string {
    switch (state) {
      case 'completed': return 'Проверено';
      case 'processing': return 'Проверяется…';
      case 'failed': return 'Ошибка';
      case 'not_started':
      default: return 'Нет сдач';
    }
  }

  labStatusLabel(status: LabCompletionStatus): string {
    switch (status) {
      case 'completed': return 'Сдано';
      case 'needs_attention': return 'Нужно внимание';
      case 'critical': return 'Критично';
      case 'in_progress': return 'В процессе';
      case 'not_started':
      default: return 'Не начато';
    }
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

  trendLabel(t: TrendLabel): string {
    switch (t) {
      case 'improving': return 'улучшение';
      case 'worsening': return 'ухудшение';
      case 'stable': return 'стабильно';
      default: return 'недостаточно данных';
    }
  }

  trendClass(t: TrendLabel): string {
    return t === 'improving' ? 'trend-up'
      : t === 'worsening' ? 'trend-down'
      : 'trend-neutral';
  }

  trendIcon(t: TrendLabel): string {
    return t === 'improving' ? '↑' : t === 'worsening' ? '↓' : '→';
  }

  criteriaTotal(c: { met: number; partial: number; missing: number; unknown: number } | undefined): number {
    if (!c) return 0;
    return c.met + c.partial + c.missing + c.unknown;
  }
}
