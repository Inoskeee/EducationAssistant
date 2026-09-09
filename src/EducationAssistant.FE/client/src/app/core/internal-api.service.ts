import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';
import {
  AnalyzeLabResponse,
  ComponentSubmissionDetailDto,
  ComponentSubmissionDto,
  CreateGroupRequest,
  CreateGroupResponse,
  CreateLabResponse,
  CreateStreamRequest,
  CreateStreamResponse,
  LabWorkDto,
  LoginRequest,
  LoginResponse,
  StudentAnalyticsDto,
  StudentGroupDto,
  StreamWithGroupsDto,
  SuspiciousFragmentsResponseDto,
  TeacherComponentSubmissionRowDto,
  TeacherGroupAnalyticsDto,
  TeacherGroupDto,
  TeacherLabWorkDto,
  TeacherStudentAnalyticsDto,
  TeacherStudentListItemDto,
  TeacherLabRubricResponse,
  UpdateLabRubricRequest,
  UpdateLabRubricResponse,
} from './api.types';

@Injectable({ providedIn: 'root' })
export class InternalApiService {
  private readonly http = inject(HttpClient);

  // If apiBaseUrl is '', requests go to same origin (or dev proxy).
  private readonly baseUrl = environment.apiBaseUrl;

  login(dto: LoginRequest) {
    return this.http.post<LoginResponse>(this.url('/api/auth/login'), dto);
  }

  getLabWorks() {
    return this.http.get<LabWorkDto[]>(this.url('/api/labs'));
  }

  getMyAnalytics() {
    return this.http.get<StudentAnalyticsDto>(this.url('/api/analytics/me'));
  }

  getStreams() {
    return this.http.get<StreamWithGroupsDto[]>(this.url('/api/education/streams'));
  }

  getStreamGroups(streamId: number) {
    return this.http.get<StudentGroupDto[]>(this.url(`/api/education/streams/${streamId}/groups`));
  }

  createStream(request: CreateStreamRequest) {
    return this.http.post<CreateStreamResponse>(this.url('/api/education/streams'), request);
  }

  createGroup(request: CreateGroupRequest) {
    return this.http.post<CreateGroupResponse>(this.url('/api/education/groups'), request);
  }

  getTeacherAnalyticsGroups() {
    return this.http.get<TeacherGroupDto[]>(this.url('/api/analytics/teacher/groups'));
  }

  getTeacherGroupStudents(groupId: number) {
    return this.http.get<TeacherStudentListItemDto[]>(this.url(`/api/analytics/teacher/groups/${groupId}/students`));
  }

  getTeacherGroupAnalytics(groupId: number, labId?: number | null) {
    const params = labId != null ? `?labId=${labId}` : '';
    return this.http.get<TeacherGroupAnalyticsDto>(this.url(`/api/analytics/teacher/groups/${groupId}${params}`));
  }

  getTeacherStudentAnalytics(groupId: number, studentId: number, labId?: number | null) {
    const params = labId != null ? `?labId=${labId}` : '';
    return this.http.get<TeacherStudentAnalyticsDto>(
      this.url(`/api/analytics/teacher/groups/${groupId}/students/${studentId}${params}`));
  }

  getTeacherLabWorks() {
    return this.http.get<TeacherLabWorkDto[]>(this.url('/api/labs/teacher'));
  }

  getTeacherLabDetail(labId: number) {
    return this.http.get<TeacherLabWorkDto>(this.url(`/api/labs/${labId}/teacher-detail`));
  }

  redetectSuspiciousFragments(submissionId: number) {
    return this.http.post<{ ok: boolean; savedCount: number; reasonCode: string | null }>(
      this.url(`/api/labs/submissions/${submissionId}/redetect-suspicious`), {});
  }

  getSubmissionSuspiciousFragments(submissionId: number) {
    return this.http.get<SuspiciousFragmentsResponseDto>(
      this.url(`/api/labs/submissions/${submissionId}/suspicious-fragments`));
  }

  downloadAssignmentFile(labId: number) {
    return this.http.get(this.url(`/api/labs/${labId}/assignment-file`), {
      responseType: 'blob',
      observe: 'response',
    });
  }

  analyzeComponent(labId: number, component: 'code' | 'report', file: File) {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<AnalyzeLabResponse>(
      this.url(`/api/labs/${labId}/components/${component}/analyze`), form);
  }

  getComponentSubmissions(labId: number, component: 'code' | 'report') {
    return this.http.get<ComponentSubmissionDto[]>(
      this.url(`/api/labs/${labId}/components/${component}/submissions`));
  }

  getComponentSubmissionDetail(submissionId: number) {
    return this.http.get<ComponentSubmissionDetailDto>(
      this.url(`/api/labs/components/submissions/${submissionId}`));
  }

  getTeacherComponentSubmissions(labId: number) {
    return this.http.get<TeacherComponentSubmissionRowDto[]>(
      this.url(`/api/labs/${labId}/teacher-component-submissions`));
  }

  getTeacherComponentSubmissionDetail(submissionId: number) {
    return this.http.get<ComponentSubmissionDetailDto>(
      this.url(`/api/labs/components/submissions/${submissionId}/teacher-detail`));
  }

  createLab(
    title: string,
    description: string,
    streamId: number,
    maxAttempts: number,
    deadlineUtc: string | null,
    assignmentFile: File,
    evaluationPrompt?: string | null,
    codeEnabled = true,
    reportEnabled = true,
  ) {
    const form = new FormData();
    form.append('title', title);
    form.append('description', description);
    form.append('streamId', streamId.toString());
    form.append('maxAttempts', maxAttempts.toString());
    if (deadlineUtc) form.append('deadlineUtc', deadlineUtc);
    if (evaluationPrompt) form.append('evaluationPrompt', evaluationPrompt);
    form.append('codeEnabled', codeEnabled.toString());
    form.append('reportEnabled', reportEnabled.toString());
    form.append('assignmentFile', assignmentFile, assignmentFile.name);
    return this.http.post<CreateLabResponse>(this.url('/api/labs'), form);
  }

  updateLab(
    labId: number,
    title: string,
    description: string,
    streamId: number,
    maxAttempts: number,
    deadlineUtc: string | null,
    assignmentFile: File | null,
    evaluationPrompt?: string | null,
    codeEnabled = true,
    reportEnabled = true,
  ) {
    const form = new FormData();
    form.append('title', title);
    form.append('description', description);
    form.append('streamId', streamId.toString());
    form.append('maxAttempts', maxAttempts.toString());
    if (deadlineUtc) form.append('deadlineUtc', deadlineUtc);
    if (evaluationPrompt) form.append('evaluationPrompt', evaluationPrompt);
    form.append('codeEnabled', codeEnabled.toString());
    form.append('reportEnabled', reportEnabled.toString());
    if (assignmentFile) form.append('assignmentFile', assignmentFile, assignmentFile.name);
    return this.http.put<void>(this.url(`/api/labs/${labId}`), form);
  }

  // ── Editable rubric ───────────────────────────────────────────────────────

  getTeacherLabRubric(labId: number) {
    return this.http.get<TeacherLabRubricResponse>(this.url(`/api/labs/${labId}/rubric`));
  }

  updateTeacherLabRubric(labId: number, request: UpdateLabRubricRequest) {
    return this.http.put<UpdateLabRubricResponse>(this.url(`/api/labs/${labId}/rubric`), request);
  }

  private url(path: string): string {
    const p = path.charAt(0) === '/' ? path : '/' + path;
    return this.baseUrl + p;
  }
}
