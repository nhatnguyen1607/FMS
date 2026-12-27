import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { acceptMove, isAtCurrentPosition, pushPage, replacePage, startPageHistory, undoMove } from './page-history';

class FakeHistory {
  pages: { state: unknown; address: string }[] = [{ state: null, address: '/before' }, { state: null, address: '/a' }];
  index = 1;
  get length() { return this.pages.length; }
  get state() { return this.pages[this.index].state; }
  get address() { return this.pages[this.index].address; }
  pushState(state: unknown, _: string, address: string) {
    this.pages = [...this.pages.slice(0, this.index + 1), { state, address }];
    this.index += 1;
  }
  replaceState(state: unknown, _: string, address = this.address) { this.pages[this.index] = { state, address }; }
  go(steps: number) { this.index += steps; }
}

describe('page history', () => {
  let history: FakeHistory;

  beforeEach(() => {
    history = new FakeHistory();
    vi.stubGlobal('window', { history });
    startPageHistory();
    pushPage(null, '/b');
    pushPage(null, '/c');
    history.go(-1);
    acceptMove();
  });
  afterEach(() => vi.unstubAllGlobals());

  const order = () => history.pages.map(page => page.address);

  test.each([['forward', 1], ['back', -1]])('staying after a step %s keeps the order', (_, steps) => {
    history.go(steps);
    undoMove(null, '/b');
    expect(history.address).toBe('/b');
    expect(order()).toEqual(['/before', '/a', '/b', '/c']);
  });

  test('a reload and a replaced address keep the number of the page', () => {
    replacePage('/b2');
    startPageHistory();
    history.go(1);
    undoMove(null, '/b2');
    expect(history.address).toBe('/b2');
    expect(order()).toEqual(['/before', '/a', '/b2', '/c']);
  });

  test('numbers a page that the browser added', () => {
    history.pushState(null, '', '/b#main-content');
    acceptMove();
    history.go(-2);
    undoMove(null, '/b#main-content');
    expect(history.address).toBe('/b#main-content');
  });

  test('restores the address when the page reached has no number', () => {
    history.go(-2);
    undoMove('roles', '/b');
    expect(history.address).toBe('/b');
    expect(history.state).toMatchObject({ tab: 'roles' });
  });

  test('reports whether history is at the current position', () => {
    expect(isAtCurrentPosition()).toBe(true);
    history.go(-1);
    expect(isAtCurrentPosition()).toBe(false);
    undoMove(null, '/b');
    expect(isAtCurrentPosition()).toBe(true);
  });

  test('replacePage keeps the given tab and defaults to null', () => {
    replacePage('/administration', 'departments');
    expect(history.address).toBe('/administration');
    expect(history.state).toMatchObject({ tab: 'departments' });
    expect(isAtCurrentPosition()).toBe(true);
    replacePage('/b2');
    expect(history.address).toBe('/b2');
    expect(history.state).toMatchObject({ tab: null });
  });
});
