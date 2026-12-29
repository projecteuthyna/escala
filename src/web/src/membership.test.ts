import { expect, test } from 'vitest';
import { createPath, joinPath, pageToGoTo, signUpPath } from './membership';

test('the page to go on to is one of the site\u2019s own', () => {
  expect(pageToGoTo('/neighbors/a1')).toBe('/neighbors/a1');
  expect(pageToGoTo('/messages?c=r1')).toBe('/messages?c=r1');
  for (const asked of [undefined, '', '/', 'messages', '//elsewhere.example', '/\\elsewhere.example', '/a\\b', '/a\nb', 'https://elsewhere.example/', ['/rooms/1'], `/${'a'.repeat(300)}`]) {
    expect(pageToGoTo(asked)).toBe('/');
  }
});

test('the way through an invitation carries the page someone was on', () => {
  expect(joinPath('K7MP4TQ9')).toBe('/join/K7MP4TQ9');
  expect(createPath()).toBe('/join');
  expect(createPath('/messages')).toBe('/join?to=%2Fmessages');
  expect(createPath('/rooms/r1')).toBe('/join?to=%2Frooms%2Fr1');
  expect(signUpPath(joinPath('K7MP4TQ9', '/rooms/r1'))).toBe('/signin?return=%2Fjoin%2FK7MP4TQ9%3Fto%3D%252Frooms%252Fr1&create=1');
});
