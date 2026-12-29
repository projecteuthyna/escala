import { expect, test } from 'vitest';
import { codeIn, createPath, joinPath, pageToGoTo, signUpPath } from './membership';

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

test('an invitation code is found in whatever it was sent in', () => {
  for (const written of ['K7MP4TQ9', 'k7mp 4tq9', ' K7MP-4TQ9 ', 'insideescala.example/join/K7MP4TQ9', 'https://insideescala.example/join/k7mp4tq9?to=%2Fmessages',
    'Come join me. Here’s your invitation: https://insideescala.example/join/K7MP4TQ9', 'https://insideescala.example/join/K7MP4TQ9.']) {
    expect(codeIn(written)).toBe('K7MP4TQ9');
  }
  expect(codeIn(' — ')).toBe('');
});
