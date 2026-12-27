import { createElement, Suspense } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, test, vi } from 'vitest';
import { LoadingPanel } from '../shared/ScreenMessages';
import type { Role } from '../shared/roles';
import { describeFrame, describeView } from './page-frame';
import { lazyPage, PageBoundary, pageLoadErrorMessage } from './PageBoundary';

const personId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const otherId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e02';

function makeSession(role: Role, facultyName: string | null = 'Khoa KHMT') {
  return { id: personId, activeAssignment: { role, facultyName } };
}

describe('describeView and describeFrame', () => {
  test('returns the expected frame class, area, and breadcrumb across roles and screens', () => {
    expect(describeFrame({ area: 'dashboard' }, makeSession('Dean'))).toEqual({
      className: 'dashboard',
      area: 'Khoa KHMT',
      current: 'Tổng quan',
    });
    expect(describeFrame({ area: 'administration', tab: 'school-data' }, makeSession('Admin', null))).toEqual({
      className: 'administration',
      area: 'Quản trị toàn trường',
      current: 'Dữ liệu các phòng',
    });
    expect(describeFrame({ area: 'administration', tab: 'people' }, makeSession('Dean'))).toEqual({
      className: 'administration',
      area: 'Khoa KHMT',
      current: 'Người dùng và quyền',
    });
    expect(describeFrame({ area: 'history' }, makeSession('Admin', null))).toEqual({
      className: 'history',
      area: 'Quản trị toàn trường',
      current: 'Lịch sử thao tác',
    });
    expect(describeFrame({ area: 'account' }, makeSession('Lecturer'))).toEqual({
      className: 'profile-page',
      area: 'Khoa KHMT',
      current: 'Thông tin tài khoản',
    });
    expect(describeFrame({ area: 'plans', planId: null }, makeSession('Secretary')).current).toBe('Phân công giảng dạy');
    expect(describeFrame({ area: 'plans', planId: otherId }, makeSession('Secretary')).current).toBe('Bản phân công');
    expect(describeView({ area: 'plans', planId: otherId }, makeSession('Secretary'))).toBe('Phân công giảng dạy');
    expect(describeView({ area: 'lecturers', lecturerId: personId }, makeSession('Lecturer'))).toBe('Hồ sơ của tôi');
    expect(describeView({ area: 'lecturers', lecturerId: otherId }, makeSession('Dean'))).toBe('Hồ sơ giảng viên');
    expect(describeFrame({ area: 'theses', id: otherId }, makeSession('Dean'))).toEqual({
      className: 'theses',
      area: 'Khoa KHMT',
      current: 'Chi tiết khóa luận',
    });
  });
});

describe('PageBoundary', () => {
  test('renders children when healthy and transitions to failed state on error', () => {
    const healthy = renderToStaticMarkup(createElement(
      PageBoundary,
      { resetKey: '/dashboard', children: createElement('p', null, 'Nội dung trang') },
    ));
    expect(healthy).toBe('<p>Nội dung trang</p>');
    expect(PageBoundary.getDerivedStateFromError()).toEqual({ failed: true });
  });

  test('renders a Vietnamese alert and reload button when failed and triggers onReload', () => {
    const onReload = vi.fn();
    const boundary = new PageBoundary({
      resetKey: '/theses',
      onReload,
      children: createElement('p', null, 'Nội dung trang'),
    });
    boundary.state = { failed: true };
    const html = renderToStaticMarkup(boundary.render() as React.ReactElement);
    expect(html).toContain('role="alert"');
    expect(html).toContain(pageLoadErrorMessage);
    expect(html).toContain('Tải lại trang');
    boundary.reload();
    expect(onReload).toHaveBeenCalledTimes(1);
  });

  test('resets failed state only when resetKey changes', () => {
    const boundary = new PageBoundary({
      resetKey: '/theses',
      children: createElement('p', null, 'OK'),
    });
    const setState = vi.fn();
    boundary.setState = setState;
    boundary.state = { failed: true };

    boundary.componentDidUpdate({ resetKey: '/theses', children: null });
    expect(setState).not.toHaveBeenCalled();

    boundary.componentDidUpdate({ resetKey: '/courses', children: null });
    expect(setState).toHaveBeenCalledWith({ failed: false });
  });
});

describe('lazyPage', () => {
  test('defers loading until rendered and displays LoadingPanel while pending', () => {
    let resolveModule: (() => void) | undefined;
    const loader = vi.fn(() => new Promise<{ DemoPage: () => null }>(resolve => {
      resolveModule = () => resolve({ DemoPage: () => null });
    }));
    const DemoPage = lazyPage(loader, 'DemoPage');
    expect(loader).not.toHaveBeenCalled();

    const html = renderToStaticMarkup(createElement(
      Suspense,
      { fallback: createElement(LoadingPanel) },
      createElement(DemoPage),
    ));
    expect(loader).toHaveBeenCalledTimes(1);
    expect(html).toContain('Đang tải dữ liệu…');
    resolveModule?.();
  });
});
