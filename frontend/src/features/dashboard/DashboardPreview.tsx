import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import type { Role } from '../../shared/roles';
import { DashboardPage } from './DashboardPage';
import type { DashboardScope } from './dashboard-api';
import { createDashboardPreview } from './dashboard-demo';

type PreviewSession = {
  name: string;
  activeAssignment: {
    role: Role;
    facultyName: string;
    department: string | null;
    portfolio: DashboardScope['portfolio'] | null;
  } | null;
};

export default function DashboardPreview({ session, onExit, exitDisabled, sessionError, onManage, accountControls }: {
  session?: PreviewSession; onExit: () => void; exitDisabled?: boolean; sessionError?: string; onManage?: () => void; accountControls?: ReactNode;
}) {
  const assignment = session?.activeAssignment;
  const [role, setRole] = useState<Role>(assignment?.role ?? (session ? 'Lecturer' : 'Dean'));
  const [approved] = useState(() => new Set<string>());
  const roleControl = useRef<HTMLSelectElement>(null);
  const focusAfterChange = useRef(false);
  const { gateway, userName } = useMemo(() => createDashboardPreview(role, approved, assignment ?? undefined), [role, approved, assignment]);
  useLayoutEffect(() => {
    if (!focusAfterChange.current) return;
    roleControl.current?.focus();
    focusAfterChange.current = false;
  }, [role]);
  return <DashboardPage key={role} gateway={gateway} userName={session?.name ?? userName} role={role} preview
    onChangeRole={session ? undefined : next => { focusAfterChange.current = true; setRole(next); }} roleControlRef={roleControl}
    onExit={onExit} exitDisabled={exitDisabled} sessionError={sessionError} onManage={onManage} accountControls={accountControls} />;
}
