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

const pageAddress = url => url.replace(/^https?:\/\/(www\.)?/i, '').replace(/\/$/, '');

const linkMatch = link => ({
  key: `link-${link.id}`,
  code: link.code,
  title: link.title,
  note: pageAddress(link.targetUrl),
  style: `${link.tag?.color ?? ''}${link.isActive ? '' : ' ended'}`,
  clicks: link.clickCount,
  acceptsExtra: link.acceptsExtra
});

const groupMatch = group => ({
  key: `group-${group.id}`,
  code: group.name,
  title: 'Group',
  note: `${group.linkIds.length} ${group.linkIds.length === 1 ? 'link' : 'links'}`,
  style: '',
  clicks: 0,
  groupId: group.id
});

export function matchByName(name, links, groups) {
  const link = links.find(item => item.code === name);
  const group = groups.find(item => item.name === name);
  return [link && linkMatch(link), group && groupMatch(group)].filter(Boolean);
}

function extraMatch(link, extra) {
  const url = new URL(link.targetUrl);
  const [path, ...rest] = extra.split('?');
  const query = rest.join('?');
  const search = [url.search.slice(1), query].filter(Boolean).join('&');
  return {
    key: `extra-${link.id}`,
    code: `${link.code}/${extra}`,
    path: [link.code, ...path.split('/').map(encodeURIComponent)].join('/')
      + (query && `?${encodeURI(query).replace(/%25([\da-f]{2})/gi, '%$1').replaceAll('#', '%23')}`),
    title: 'With an extra part',
    note: pageAddress(`${url.origin}${url.pathname.replace(/\/$/, '')}/${path}${search && `?${search}`}`),
    style: link.isActive ? '' : 'ended'
  };
}

function findExtra(text, links) {
  const [, code, extra] = text.match(/^([a-z\d-]+)[ /]+(.+)$/i) ?? [];
  const link = code && links.find(item => 
    item.acceptsExtra && URL.canParse(item.targetUrl) && item.code.toLowerCase() === code.toLowerCase());
  return link && !extra.split(/[/\\]/).includes('..') ? [extraMatch(link, extra), linkMatch(link)] : [];
}

export function findMatches(text, links, groups) {
  const name = text.replace(/^\//, '');
  const words = name.toLowerCase();
  if (!words) {
    return [];
  }

  const extra = findExtra(name, links);
  const matches = [
    ...links
      .filter(link => [link.code, link.title, link.targetUrl].some(value => value.toLowerCase().includes(words)))
      .map(linkMatch),
    ...groups
      .filter(group => group.name.toLowerCase().includes(words))
      .map(groupMatch)
  ].sort((a, b) => searchRank(a.code, words) - searchRank(b.code, words) || b.clicks - a.clicks);
  return [...extra, ...matches.filter(match => match.key !== extra[1]?.key)];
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
    ...(isGroup ? { type: 'button' } : { href: `/${match.path ?? match.code}`, target: '_blank', rel: 'noreferrer' }),
    onclick: onOpen
  },
    element('span', { class: `code ${match.style}` }, `/${match.code}`),
    element('span', { class: 'result-text' }, element('strong', {}, match.title), ` ${match.note}`),
    active ? element('strong', {}, 'Enter') : null);
}
