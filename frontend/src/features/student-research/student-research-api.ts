import type { Page } from '../../shared/list-query';
import type { ConferenceState, ProjectResult, ProjectState } from '../../shared/student-research-words';

export type NamedRef = { id: string; name: string };
export type DepartmentOption = { id: string; name: string; facultyId: string };
export type FileRef = { name: string };

export type ProjectLeaderRef = { id: string; code: string; name: string };

export type ProjectMember = {
  id: string;
  code: string;
  name: string;
  className: string | null;
  isLeader: boolean;
};

export type StudentProjectSummary = {
  id: string;
  title: string;
  academicYear: number;
  supervisor: NamedRef;
  department: NamedRef | null;
  faculty: NamedRef;
  leader: ProjectLeaderRef;
  memberCount: number;
  dueOn: string;
  state: ProjectState;
  overdue: boolean;
  mayDecide: boolean;
  waitingSince: string | null;
};

export type StudentProjectCounts = {
  waiting: number;
  returned: number;
  inProgress: number;
  submitted: number;
  finished: number;
  overdue: number;
};

export type StudentProjectPage = Page<StudentProjectSummary> & {
  counts: StudentProjectCounts;
  years: number[];
};

export type StudentProjectActions = {
  canEdit: boolean;
  canEndorse: boolean;
  canApprove: boolean;
  canReturn: boolean;
  canSubmitReport: boolean;
  canRecordResult: boolean;
  canCorrectResult: boolean;
};

export type ResultCorrection = {
  id: string;
  correctedAt: string;
  correctedBy: string | null;
  before: ProjectResult;
  after: ProjectResult;
  reason: string;
  replacedMinutes: FileRef | null;
};

export type StudentProjectDetail = StudentProjectSummary & {
  members: ProjectMember[];
  endorsedBy: string | null;
  endorsedAt: string | null;
  approvedBy: string | null;
  approvedAt: string | null;
  returnReason: string | null;
  reportFile: FileRef | null;
  minutesFile: FileRef | null;
  corrections: ResultCorrection[];
  createdAt: string;
  version: string;
  actions: StudentProjectActions;
};

export type ConferenceSummary = {
  id: string;
  name: string;
  heldOn: string;
  place: string;
  faculty: NamedRef;
  state: ConferenceState;
  hasProceedings: boolean;
  mayDecide: boolean;
  waitingSince: string | null;
};

export type ConferenceCounts = {
  waiting: number;
  returned: number;
  approved: number;
  withProceedings: number;
};

export type ConferencePage = Page<ConferenceSummary> & {
  counts: ConferenceCounts;
};

export type ConferenceActions = {
  canEdit: boolean;
  canEndorse: boolean;
  canApprove: boolean;
  canReturn: boolean;
  canUploadProceedings: boolean;
};

export type ConferenceDetail = ConferenceSummary & {
  createdBy: string;
  planFile: FileRef | null;
  proceedingsFile: FileRef | null;
  endorsedBy: string | null;
  endorsedAt: string | null;
  approvedBy: string | null;
  approvedAt: string | null;
  returnReason: string | null;
  version: string;
  actions: ConferenceActions;
};

export type CreateResult = { id: string };
