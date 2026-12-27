import { useEffect, useState } from 'react';
import { Dialog } from '../shared/Dialogs';

/** Signing in happens in another tab, so the text typed in this one is not lost. */
export function SessionExpiredDialog({ onResume, onClose }: { onResume: () => Promise<boolean>; onClose: () => void }) {
  const [error, setError] = useState('');

  useEffect(() => {
    const check = () => void onResume();
    window.addEventListener('focus', check);
    return () => window.removeEventListener('focus', check);
  }, [onResume]);

  async function resume() {
    setError('');
    if (!await onResume()) setError('Bạn chưa đăng nhập lại. Hãy đăng nhập ở thẻ mới rồi quay lại đây.');
  }

  return <Dialog heading="Phiên đăng nhập đã hết hạn" error={error} canLeave={() => true} onClose={onClose}>
    <p>Hãy đăng nhập lại ở thẻ mới rồi quay về trang này. Nội dung bạn đang nhập vẫn còn, sau đó bấm lại thao tác vừa rồi.</p>
    <div className="workspace-inline">
      <a className="workspace-button workspace-primary" href="/login" target="_blank" rel="noopener">Đăng nhập lại</a>
      <button className="workspace-button" type="button" onClick={() => void resume()}>Tôi đã đăng nhập</button>
    </div>
  </Dialog>;
}
