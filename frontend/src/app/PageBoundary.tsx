import { Component, lazy } from 'react';
import type { ComponentType, LazyExoticComponent, ReactNode } from 'react';

export const pageLoadErrorMessage = 'Không thể tải trang này. Có thể hệ thống vừa cập nhật phiên bản mới hoặc kết nối bị gián đoạn.';

export function lazyPage<Module, Name extends keyof Module>(
  load: () => Promise<Module>,
  name: Name,
): LazyExoticComponent<Module[Name] extends ComponentType<infer Props> ? ComponentType<Props> : never> {
  return lazy(() => load().then(module => ({
    default: module[name] as Module[Name] extends ComponentType<infer Props> ? ComponentType<Props> : never,
  })));
}

type Props = {
  resetKey: string;
  onReload?: () => void;
  renderError?: (reload: () => void) => ReactNode;
  children: ReactNode;
};

type State = { failed: boolean };

/** Catches failed lazy imports (for example after a deployment or lost connection) without unmounting the frame. */
export class PageBoundary extends Component<Props, State> {
  state: State = { failed: false };

  static getDerivedStateFromError(): State {
    return { failed: true };
  }

  componentDidUpdate(prevProps: Props) {
    if (this.state.failed && prevProps.resetKey !== this.props.resetKey) {
      this.setState({ failed: false });
    }
  }

  reload = () => {
    if (this.props.onReload) this.props.onReload();
    else window.location.reload();
  };

  render() {
    if (!this.state.failed) return this.props.children;
    if (this.props.renderError) return this.props.renderError(this.reload);
    return <div className="workspace-load-error" role="alert">
      <span>{pageLoadErrorMessage}</span>
      <button className="workspace-button" type="button" onClick={this.reload}>Tải lại trang</button>
    </div>;
  }
}
