import { element } from './dom.js';

const protocol = /^https?:\/\//i;
const localHost = /^(localhost|\d{1,3}(\.\d{1,3}){3}|\[[\da-f:]+\])(:\d+)?([/?#]|$)/i;
const siteName = /^[\p{L}\d-]+(\.[\p{L}\d-]+)+(:\d+)?([/?#]|$)/iu;

export const hasProtocol = text => protocol.test(text);
export const looksLikeAddress = text => [protocol, localHost, siteName].some(pattern => pattern.test(text));
export const toAddress = text => hasProtocol(text) ? text : `${localHost.test(text) ? 'http' : 'https'}://${text}`;
export const sameAddress = (a, b) => [a, b]
  .map(url => url.replace(protocol, '').replace(/^www\./i, '').replace(/\/$/, ''))
  .every((url, _, [first]) => url === first);

export function searchRank(code, text) {
  if (code.toLowerCase() === text) {
    return 0;
  }
  return code.toLowerCase().startsWith(text) ? 1 : 2;
}

export function findMatches(text, links, groups) {
  const words = text.replace(/^\//, '').toLowerCase();
  if (!words) {
    return [];
  }

  return [
    ...links
      .filter(link => [link.code, link.title, link.targetUrl].some(value => value.toLowerCase().includes(words)))
      .map(link => ({
        key: `link-${link.id}`,
        code: link.code,
        title: link.title,
        note: link.targetUrl.replace(/^https?:\/\/(www\.)?/i, '').replace(/\/$/, ''),
        style: `${link.tag?.color ?? ''}${link.isActive ? '' : ' ended'}`,
        clicks: link.clickCount
      })),
    ...groups
      .filter(group => group.name.toLowerCase().includes(words))
      .map(group => ({
        key: `group-${group.id}`,
        code: group.name,
        title: 'Group',
        note: `${group.linkIds.length} ${group.linkIds.length === 1 ? 'link' : 'links'}`,
        style: '',
        clicks: 0,
        groupId: group.id
      }))
  ].sort((a, b) => searchRank(a.code, words) - searchRank(b.code, words) || b.clicks - a.clicks);
}

export function resultRow(match, active, onOpen) {
  const isGroup = match.groupId !== undefined;
  return element(isGroup ? 'button' : 'a', {
    class: `result${active ? ' active' : ''}`,
    id: `result-${match.key}`,
    role: 'option',
    'aria-selected': String(active),
    tabindex: -1,
    title: `/${match.code}`,
    ...(isGroup ? { type: 'button' } : { href: `/${match.code}`, target: '_blank', rel: 'noreferrer' }),
    onclick: onOpen
  },
    element('span', { class: `code ${match.style}` }, `/${match.code}`),
    element('span', { class: 'result-text' }, element('strong', {}, match.title), ` ${match.note}`),
    active ? element('strong', {}, 'Enter') : null);
}
