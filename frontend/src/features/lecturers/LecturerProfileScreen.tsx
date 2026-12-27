import { ProfileHead } from '../../shared/ProfileParts';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import { GeneralSection } from './GeneralSection';
import { describeTitles } from './lecturers-api';
import type { LecturerProfile } from './lecturers-api';
import { QualificationsSection } from './QualificationsSection';
import { ResearchSection } from './ResearchSection';
import { RoleBadges } from './RoleBadges';

export type ProfileChange = {
  /** The part of the address after the person, for example `/research`. */
  path: string;
  method: 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  success: string;
  onSuccess?: () => void;
};

export function LecturerProfileScreen({ lecturerId }: { lecturerId: string }) {
  const path = `/lecturers/${lecturerId}`;
  const profile = useServerData<LecturerProfile>(path);
  const action = useAction();
  const busy = action.busy || profile.loading;

  function save({ onSuccess, ...change }: ProfileChange) {
    void action.run({
      ...change,
      path: `${path}${change.path}`,
      onSuccess: () => { onSuccess?.(); profile.reload(); },
    });
  }

  return <>
    <ScreenMessages action={action} sources={[profile]} />
    {profile.loading && !profile.data && <LoadingPanel />}
    {profile.data && <div className="profile-layout" aria-busy={profile.loading}>
      <ProfileHead label="Tóm tắt giảng viên" name={profile.data.name}>
        <p className="profile-scope">{describeTitles(profile.data) ?? 'Chưa cập nhật học hàm, học vị'}</p>
        <RoleBadges roles={profile.data.roles} />
      </ProfileHead>
      <div className="profile-sections">
        <GeneralSection lecturer={profile.data} />
        <ResearchSection lecturer={profile.data} busy={busy} onSave={save} />
      </div>
      <QualificationsSection group="education" lecturer={profile.data} busy={busy} error={action.error} onSave={save} />
      <QualificationsSection group="certificates" lecturer={profile.data} busy={busy} error={action.error} onSave={save} />
    </div>}
  </>;
}
