import { useSyncExternalStore } from 'react';
import { cancelUpload, readUpload, subscribeUpload } from './uploads';
import './UploadProgress.css';

/** Belongs beside the button that sends a file. Shows nothing when no file is on its way. */
export function UploadProgress() {
  const upload = useSyncExternalStore(subscribeUpload, readUpload);
  if (!upload) return null;
  return <div className="upload-progress">
    <p>{upload.isSent ? 'Đã tải xong, đang kiểm tra và lưu tệp…' : `Đang tải tệp lên: ${upload.percent}%`}</p>
    <progress aria-label="Tiến độ tải tệp lên" max={100} value={upload.isSent ? undefined : upload.percent} />
    {!upload.isSent && <button className="workspace-button" type="button" onClick={cancelUpload}>Hủy tải lên</button>}
  </div>;
}
