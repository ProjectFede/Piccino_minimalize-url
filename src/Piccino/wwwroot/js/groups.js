import { element, icon } from './dom.js';
import { groupLinkRow } from './links.js';
import { linkCount } from './tags.js';

export function groupItems(groups, onChoose, onManage) {
  return [
    ...groups.map(group => ({
      label: `/${group.name}`, note: linkCount(group.linkIds.length), icon: 'group', run: () => onChoose(group)
    })),
    { label: 'Manage groups', icon: 'edit', className: 'manage', run: onManage }
  ];
}

export function groupPage(group, links, { onAdd, onOpen, onRemove }) {
  const chosen = group.linkIds.map(id => links.find(link => link.id === id)).filter(Boolean);
  return [
    element('div', { class: 'view-head' },
      element('div', {},
        element('h2', { class: 'group-title' }, `/${group.name}`),
        element('p', { class: 'muted' }, `Type ${location.host}/${group.name} to open everything at once.`)),
      element('div', { class: 'view-actions' },
        element('button', { type: 'button', class: 'box button', 'data-key': 'group-add', onclick: onAdd }, icon('plus'), 'Add links'),
        element('button', {
          type: 'button',
          class: 'box button accent',
          disabled: chosen.length === 0,
          'data-key': 'group-open',
          onclick: onOpen
        }, icon('open'), `Open ${linkCount(chosen.length)}`))),
    chosen.length
      ? element('ul', { class: 'box rows' }, ...chosen.map(link => groupLinkRow(link, () => onRemove(link))))
      : element('p', { class: 'box empty' }, 'This group is empty. Add the links you want to open together.'),
    chosen.length ? element('p', { class: 'muted' }, 'Links open from top to bottom. Drag them to change the order.') : null
  ].filter(Boolean);
}

export function groupRow(group, links, { onSave, onDelete }) {
  const name = element('input', {
    class: 'box input',
    value: group.name,
    maxlength: 30,
    autocomplete: 'off',
    autocapitalize: 'none',
    spellcheck: 'false',
    'aria-label': `Name of group ${group.name}`,
    'data-key': `group-name-${group.id}`,
    onchange: () => onSave({ name: name.value, linkIds: group.linkIds })
  });

  return element('li', {},
    name,
    element('span', { class: 'muted' }, linkCount(group.linkIds.length)),
    element('button', {
      type: 'button',
      class: 'box button delete',
      title: 'Delete',
      'aria-label': `Delete group ${group.name}`,
      onclick: onDelete
    }, icon('delete')),
    element('div', { class: 'chips' }, ...links
      .filter(link => group.linkIds.includes(link.id))
      .map(link => element('button', {
        type: 'button',
        class: `tag ${link.tag?.color ?? ''}`,
        title: `Remove /${link.code} from the group`,
        'aria-label': `Remove /${link.code} from the group`,
        onclick: () => onSave({ name: group.name, linkIds: group.linkIds.filter(id => id !== link.id) })
      }, `/${link.code}`, icon('close')))));
}
