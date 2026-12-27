import { useRef, useState } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { missingValue } from '../../shared/ProfileParts';
import type { ProfileChange } from './LecturerProfileScreen';
import type { LecturerProfile, Qualification } from './lecturers-api';
import { ProfileSection } from './ProfileSection';
import { emptyQualification, qualificationRequest, valuesOf } from './qualification-form';
import type { QualificationValues } from './qualification-form';
import { describeDetail, groupOf, qualificationGroups } from './qualification-groups';
import type { QualificationGroup } from './qualification-groups';
import { QualificationForm } from './QualificationForm';

const newEntry = 'new';

export function QualificationsSection({ group, lecturer, busy, error = '', onSave }: {
  group: QualificationGroup;
  lecturer: LecturerProfile;
  busy: boolean;
  error?: string;
  onSave: (change: ProfileChange) => void;
}) {
  const { heading, icon, noun, titleLabel, detailLabel, newKind, empty } = qualificationGroups[group];
  const [openForm, setOpenForm] = useState<string | null>(null);
  const [deleting, setDeleting] = useState<Qualification | null>(null);
  const [deleteSent, setDeleteSent] = useState(false);
  const section = useRef<HTMLElement>(null);
  const entries = lecturer.qualifications.filter(({ kind }) => groupOf(kind) === group);
  const actionsDisabled = busy || openForm !== null;

  function close() {
    setOpenForm(null);
    section.current?.focus();
  }

  function add(values: QualificationValues) {
    onSave({ path: '/qualifications', method: 'POST', body: qualificationRequest(values), success: `Đã thêm ${noun}.`, onSuccess: close });
  }

  function change(id: string, values: QualificationValues) {
    onSave({ path: `/qualifications/${id}`, method: 'PUT', body: qualificationRequest(values), success: `Đã cập nhật ${noun}.`, onSuccess: close });
  }

  function confirmRemove({ id, title }: Qualification) {
    setDeleteSent(true);
    onSave({
      path: `/qualifications/${id}`,
      method: 'DELETE',
      success: `Đã xóa ${noun} "${title}".`,
      onSuccess: () => { setDeleting(null); section.current?.focus(); },
    });
  }

  return <ProfileSection ref={section} heading={heading} icon={icon} count={entries.length}
    action={lecturer.canEdit && openForm !== newEntry && <button className="workspace-button workspace-edit" type="button"
      disabled={actionsDisabled} onClick={() => setOpenForm(newEntry)}>Thêm {noun}</button>}>
    {openForm === newEntry && <QualificationForm group={group} initialValues={emptyQualification(newKind)} submitLabel={`Thêm ${noun}`}
      busy={busy} onSubmit={add} onCancel={close} />}
    {entries.length === 0 && openForm !== newEntry && <p className="workspace-empty">
      {empty}{lecturer.canEdit && ` Chọn Thêm ${noun} để nhập mục đầu tiên.`}
    </p>}
    {entries.length > 0 && <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label={`Bảng ${heading}`}>
      <table className={`workspace-table workspace-stack-table qualifications-table${lecturer.canEdit ? ' has-actions' : ''}`}>
        <thead><tr>
          <th scope="col">Năm</th>
          <th scope="col">{titleLabel}</th>
          <th scope="col">{detailLabel}</th>
          <th scope="col">Nơi cấp</th>
          {lecturer.canEdit && <th scope="col">Thao tác</th>}
        </tr></thead>
        <tbody>{entries.map(entry => openForm === entry.id
          ? <tr className="qualification-edit-row" key={entry.id}>
            <td colSpan={5}>
              <QualificationForm group={group} initialValues={valuesOf(entry)} submitLabel="Lưu thay đổi"
                busy={busy} onSubmit={values => change(entry.id, values)} onCancel={close} />
            </td>
          </tr>
          : <tr key={entry.id}>
            <td className="workspace-tabular" data-label="Năm">{entry.issuedYear}</td>
            <td className="qualification-title" data-label={titleLabel}>{entry.title}</td>
            <td data-label={detailLabel}>{describeDetail(entry) ?? <span className="workspace-muted">{missingValue}</span>}</td>
            <td data-label="Nơi cấp">{entry.issuer}</td>
            {lecturer.canEdit && <td className="qualification-actions">
              <div className="workspace-inline">
                <button className="workspace-button workspace-edit" type="button" disabled={actionsDisabled}
                  aria-label={`Sửa ${entry.title}, ${entry.issuedYear}`} onClick={() => setOpenForm(entry.id)}>Sửa</button>
                <button className="workspace-button workspace-danger" type="button" disabled={actionsDisabled}
                  aria-label={`Xóa ${entry.title}, ${entry.issuedYear}`} onClick={() => { setDeleteSent(false); setDeleting(entry); }}>Xóa</button>
              </div>
            </td>}
          </tr>)}</tbody>
      </table>
    </div>}
    {deleting && <ConfirmDialog
      heading={`Xóa ${noun}`}
      confirmLabel="Xóa"
      danger
      busy={busy}
      error={deleteSent ? error : ''}
      onConfirm={() => confirmRemove(deleting)}
      onClose={() => setDeleting(null)}>
      <p>Xóa {noun} &quot;{deleting.title}&quot; ({deleting.issuer}, {deleting.issuedYear}) của {lecturer.name}?</p>
    </ConfirmDialog>}
  </ProfileSection>;
}
