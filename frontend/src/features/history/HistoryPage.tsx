import { useAddressQuery } from '../../shared/address-query';
import { historyAddress } from './history-address';
import { emptyHistoryQuery } from './history-query';
import { HistoryScreen } from './HistoryScreen';
import './history.css';

export function HistoryPage() {
  const [query, setQuery] = useAddressQuery(historyAddress, emptyHistoryQuery);

  return <>
    <div className="workspace-page-heading">
      <div>
        <h1>Lịch sử thao tác</h1>
        <p>Nhật ký các thay đổi dữ liệu và phân quyền trong hệ thống</p>
      </div>
    </div>
    <HistoryScreen query={query} onQueryChange={setQuery} />
  </>;
}
