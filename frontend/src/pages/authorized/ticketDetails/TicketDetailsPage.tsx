import { IconButton } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { HttpStatusCode, isAxiosError } from 'axios';
import {
  ArrowLeft,
  Check,
  ClipboardPenLine,
  Download,
  ExternalLink,
  Eye,
  Paperclip,
  Pencil,
  Play,
  RotateCcw,
  X,
} from 'lucide-react';
import { useRef, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { getStatus } from '../../../api/client';
import { fixPlanKey } from '../../../api/fixPlan';
import { membersQuery, ProjectRole } from '../../../api/members';
import { softwareQuery } from '../../../api/software';
import {
  changeTicketStatus,
  editTicket,
  manageTicket,
  ticketAttachmentUrl,
  ticketQuery,
  TicketStatus,
  ticketsKey,
} from '../../../api/tickets';
import type { TicketPriority, TicketResponseDto } from '../../../api/tickets';
import { useProjectWorkspace } from '../../../components/ProjectLayout/useProjectWorkspace';
import { formatDate, formatDateTime } from '../../../shared/helpers/dates';
import { fieldValue, mutationError } from '../../../shared/helpers/forms';
import {
  priorityLabels,
  priorityOptions,
  statusLabels,
} from '../../../shared/helpers/ticketLabels';
import { Button } from '../../../shared/ui/Button';
import { EditDialog } from '../../../shared/ui/EditDialog';
import { Input } from '../../../shared/ui/Input';
import { Loader, QueryError } from '../../../shared/ui/QueryState';
import { Select } from '../../../shared/ui/Select';
import { Textarea } from '../../../shared/ui/Textarea';
import { TicketStatusBadge } from '../../../shared/ui/TicketStatusBadge';
import { WorkspaceHeading } from '../../../shared/ui/Workspace';
import { TicketComments } from './components/TicketComments';
import styles from './TicketDetailsPage.module.css';

enum TicketEditorKind {
  Details = 'details',
  Planning = 'planning',
  Status = 'status',
}

const isWebUrl = (value: string) => {
  try {
    return ['http:', 'https:'].includes(new URL(value).protocol);
  } catch {
    return false;
  }
};

const statusActions = {
  [TicketStatus.InProgress]: { label: 'Взять в работу', Icon: Play },
  [TicketStatus.Fixed]: { label: 'Отметить исправленным', Icon: Check },
  [TicketStatus.OnReview]: { label: 'Взять на проверку', Icon: Eye },
  [TicketStatus.NeedsRework]: {
    label: 'Вернуть на доработку',
    Icon: RotateCcw,
  },
  [TicketStatus.Closed]: { label: 'Закрыть тикет', Icon: Check },
} as const;

type ActionStatus = keyof typeof statusActions;
type Editor =
  | { kind: TicketEditorKind.Details | TicketEditorKind.Planning }
  | { kind: TicketEditorKind.Status; status: ActionStatus };

const attachmentSizeError = 'Файл не должен быть больше 5 МБ.';
const attachmentTypeError = 'Выберите непустой файл PNG, SVG, JPG или JPEG.';

const validateAttachment = (file: File | null | undefined) => {
  if (!file) return undefined;
  if (file.size > 5 * 1024 * 1024) return attachmentSizeError;
  if (!file.size || !/\.(png|svg|jpe?g)$/i.test(file.name)) {
    return attachmentTypeError;
  }
};

const ticketSaveError = (error: unknown) => {
  if (getStatus(error) === HttpStatusCode.Conflict) {
    return 'Переход недоступен. Закройте окно и проверьте текущий статус тикета.';
  }
  if (getStatus(error) === HttpStatusCode.PayloadTooLarge) {
    return attachmentSizeError;
  }
  if (
    isAxiosError<{ code?: string }>(error) &&
    error.response?.data.code === 'InvalidAttachment'
  ) {
    return 'Содержимое файла не соответствует формату.';
  }
  return mutationError(error);
};

export const TicketDetailsPage = () => {
  const { ticketId = '' } = useParams();
  const { project, user } = useProjectWorkspace();
  const currentPath = `/projects/${project.id}/tickets`;
  const from = useLocation().state?.returnTo as string | undefined;
  const returnTo = from?.startsWith(`/projects/${project.id}/`)
    ? from
    : currentPath;
  const query = ticketQuery(project.id, ticketId);
  const ticket = useQuery(query);
  const members = useQuery(membersQuery(project.id));
  const software = useQuery(softwareQuery(project.id));
  const client = useQueryClient();
  const [editor, setEditor] = useState<Editor>();
  const [formError, setFormError] = useState<string>();
  const [attachment, setAttachment] = useState<File | null>();
  const attachmentInput = useRef<HTMLInputElement>(null);
  const focusNextAttachmentAction = useRef(false);
  const focusAttachmentAction = (button: HTMLButtonElement | null) => {
    if (button && focusNextAttachmentAction.current) {
      focusNextAttachmentAction.current = false;
      button.focus();
    }
  };
  const attachmentName =
    attachment === undefined ? ticket.data?.attachmentName : attachment?.name;
  const attachmentError = validateAttachment(attachment);
  const save = useMutation({
    mutationFn: async (form: FormData) => {
      if (editor?.kind === TicketEditorKind.Details)
        return editTicket(
          project.id,
          ticketId,
          {
            softwareId: fieldValue(form, 'softwareId'),
            description: fieldValue(form, 'description'),
            steps: fieldValue(form, 'steps'),
          },
          attachment,
        );
      if (editor?.kind === TicketEditorKind.Planning)
        return manageTicket(project.id, ticketId, {
          assigneeId: fieldValue(form, 'assigneeId') || null,
          priority: (fieldValue(form, 'priority') as TicketPriority) || null,
          deadline: fieldValue(form, 'deadline') || null,
        });
      if (editor?.kind === TicketEditorKind.Status)
        return changeTicketStatus(
          project.id,
          ticketId,
          editor.status === TicketStatus.Fixed
            ? {
                status: editor.status,
                mergeRequestUrl: fieldValue(form, 'mergeRequestUrl'),
                releaseVersion: fieldValue(form, 'releaseVersion'),
              }
            : { status: editor.status },
        );
    },
    onSuccess: (updated) => {
      if (updated) {
        client.setQueryData(query.queryKey, updated);
        client.setQueryData<TicketResponseDto[]>(
          ticketsKey(project.id),
          (rows) => rows?.map((row) => (row.id === updated.id ? updated : row)),
        );
      }
      void client.invalidateQueries({ queryKey: ticketsKey(project.id) });
      void client.invalidateQueries({ queryKey: fixPlanKey(project.id) });
      setEditor(undefined);
    },
    onError: (error) => {
      if (getStatus(error) === HttpStatusCode.Conflict) {
        void client.invalidateQueries({
          queryKey: query.queryKey,
          exact: true,
        });
      }
    },
  });
  const open = (next: Editor) => {
    save.reset();
    setFormError(undefined);
    setAttachment(undefined);
    setEditor(next);
  };
  const close = () => setEditor(undefined);
  const submit = (data: FormData) => {
    if (
      editor?.kind === TicketEditorKind.Details &&
      (!fieldValue(data, 'description') || !fieldValue(data, 'steps'))
    ) {
      setFormError('Заполните описание и шаги воспроизведения.');
      return;
    }
    if (
      editor?.kind === TicketEditorKind.Status &&
      editor.status === TicketStatus.Fixed &&
      (!isWebUrl(fieldValue(data, 'mergeRequestUrl')) ||
        !fieldValue(data, 'releaseVersion'))
    ) {
      setFormError(
        'Укажите ссылку на merge request (http или https) и версию релиза.',
      );
      return;
    }
    setFormError(undefined);
    save.mutate(data);
  };
  const back = (
    <Link to={returnTo} className={styles.back}>
      <ArrowLeft size={16} aria-hidden="true" /> Назад к списку
    </Link>
  );

  if (ticket.isPending || members.isPending || software.isPending)
    return (
      <div className={styles.page}>
        {back}
        <Loader />
      </div>
    );
  const notFound = getStatus(ticket.error) === HttpStatusCode.NotFound;
  if (notFound || !ticket.data)
    return (
      <div className={styles.page}>
        {back}
        <QueryError
          message={
            notFound ? 'Тикет не найден.' : 'Не удалось загрузить тикет.'
          }
          onRetry={notFound ? undefined : () => void ticket.refetch()}
        />
      </div>
    );
  if (
    (members.isError && !members.data) ||
    (software.isError && !software.data)
  )
    return (
      <div className={styles.page}>
        {back}
        <QueryError
          message="Не удалось загрузить данные проекта."
          onRetry={() => {
            void members.refetch();
            void software.refetch();
          }}
        />
      </div>
    );

  const item = ticket.data;
  const role = members.data?.find(({ userId }) => userId === user.id)?.role;
  const canTest = role === ProjectRole.Tester || role === ProjectRole.TeamLead;
  const canDevelop =
    (role === ProjectRole.Developer || role === ProjectRole.TeamLead) &&
    item.assigneeId === user.id;
  const stepsAllowed: ActionStatus[] = [];
  if (
    canDevelop &&
    [
      TicketStatus.New,
      TicketStatus.InProgress,
      TicketStatus.Fixed,
      TicketStatus.NeedsRework,
    ].includes(item.status)
  ) {
    if (item.status !== TicketStatus.InProgress)
      stepsAllowed.push(TicketStatus.InProgress);
    stepsAllowed.push(TicketStatus.Fixed);
  }
  if (
    canTest &&
    [
      TicketStatus.Fixed,
      TicketStatus.OnReview,
      TicketStatus.NeedsRework,
      TicketStatus.Closed,
    ].includes(item.status)
  ) {
    if (item.status !== TicketStatus.OnReview)
      stepsAllowed.push(TicketStatus.OnReview);
    if (item.status !== TicketStatus.NeedsRework)
      stepsAllowed.push(TicketStatus.NeedsRework);
    if (item.status !== TicketStatus.Closed)
      stepsAllowed.push(TicketStatus.Closed);
  }
  const softwareOptions = (software.data ?? []).map(({ id, name }) => ({
    value: id,
    label: name,
  }));
  const assignees = (members.data ?? [])
    .filter(({ role: memberRole }) => memberRole !== ProjectRole.Tester)
    .map(({ userId, fullName }) => ({ value: userId, label: fullName }));
  const titleLine = item.description.split('\n')[0]?.trim() || 'Тикет';
  const title =
    titleLine.length > 112 ? `${titleLine.slice(0, 111)}…` : titleLine;
  const info = [
    ['Ответственный', item.assigneeFullName ?? 'Не назначен'],
    ['Дедлайн', formatDate(item.deadline)],
    ['Автор', item.authorFullName || 'Не указан'],
    ['Создан', formatDateTime(item.createdAt)],
    [
      'ПО проекта',
      softwareOptions.find(({ value }) => value === item.softwareId)?.label ??
        'Не найдено',
    ],
  ];
  const statusTitle =
    editor?.kind === TicketEditorKind.Status
      ? statusActions[editor.status].label
      : '';
  const canShowFix = Boolean(item.mergeRequestUrl || item.releaseVersion);
  const attachmentUrl = ticketAttachmentUrl(project.id, item.id);

  return (
    <div className={styles.page}>
      {back}
      <WorkspaceHeading title={title} context={project.name} />
      <div className={styles.toolbar}>
        <div className={styles.badges}>
          <TicketStatusBadge status={item.status} />
          <span className={styles.priority}>
            {item.priority
              ? `${priorityLabels[item.priority]} приоритет`
              : 'Без приоритета'}
          </span>
        </div>
        <div className={styles.actions}>
          {canTest && (
            <Button
              variant="outlined"
              startIcon={<Pencil size={16} />}
              onClick={() => open({ kind: TicketEditorKind.Details })}
            >
              Изменить тикет
            </Button>
          )}
          {role === ProjectRole.TeamLead && (
            <Button
              variant="outlined"
              startIcon={<ClipboardPenLine size={16} />}
              onClick={() => open({ kind: TicketEditorKind.Planning })}
            >
              Назначение
            </Button>
          )}
          {stepsAllowed.map((status) => {
            const { label, Icon } = statusActions[status];
            return (
              <Button
                key={status}
                variant={
                  status === TicketStatus.Fixed ||
                  status === TicketStatus.Closed ||
                  status === TicketStatus.OnReview
                    ? 'contained'
                    : 'outlined'
                }
                startIcon={<Icon size={16} />}
                onClick={() => open({ kind: TicketEditorKind.Status, status })}
              >
                {status === TicketStatus.Fixed &&
                item.status === TicketStatus.Fixed
                  ? 'Обновить исправление'
                  : label}
              </Button>
            );
          })}
        </div>
      </div>
      <div className={styles.details}>
        <div className={styles.panel}>
          <div className={styles.section}>
            <div className={styles.subtitle}>Описание бага</div>
            <div className={styles.text}>
              {item.description || 'Не указано'}
            </div>
          </div>
          <div className={styles.section}>
            <div className={styles.subtitle}>Шаги воспроизведения</div>
            <div className={styles.text}>{item.steps || 'Не указаны'}</div>
          </div>
          {item.attachmentName && (
            <div className={styles.section}>
              <div className={styles.subtitle}>Вложение</div>
              <div className={styles.attachmentRow}>
                <a
                  className={styles.link}
                  href={attachmentUrl}
                  target="_blank"
                  rel="noreferrer"
                >
                  <Paperclip size={16} aria-hidden="true" />
                  <span className={styles.attachmentName}>
                    {item.attachmentName}
                  </span>
                </a>
                <IconButton
                  href={`${attachmentUrl}?download=true`}
                  aria-label="Скачать вложение"
                  title="Скачать вложение"
                  size="small"
                >
                  <Download size={17} />
                </IconButton>
              </div>
            </div>
          )}
        </div>
        <div className={styles.aside}>
          <div className={styles.panel}>
            <div className={styles.section}>
              <div className={styles.subtitle}>О тикете</div>
              <div className={styles.info}>
                {info.map(([label, value]) => (
                  <div key={label} className={styles.infoItem}>
                    <div className={styles.label}>{label}</div>
                    <div>{value}</div>
                  </div>
                ))}
              </div>
            </div>
          </div>
          {canShowFix && (
            <div className={styles.fix}>
              {item.mergeRequestUrl &&
                (isWebUrl(item.mergeRequestUrl) ? (
                  <a
                    href={item.mergeRequestUrl}
                    target="_blank"
                    rel="noreferrer"
                    className={styles.link}
                  >
                    <ExternalLink size={16} /> Merge request
                  </a>
                ) : (
                  <span>{item.mergeRequestUrl}</span>
                ))}
              {item.releaseVersion && (
                <span className={styles.version}>{item.releaseVersion}</span>
              )}
            </div>
          )}
        </div>
      </div>
      <TicketComments key={item.id} ticketId={item.id} member={Boolean(role)} />
      {editor && (
        <EditDialog
          title={
            editor.kind === TicketEditorKind.Details
              ? 'Изменить тикет'
              : editor.kind === TicketEditorKind.Planning
                ? 'Назначение тикета'
                : statusTitle
          }
          confirm={
            editor.kind === TicketEditorKind.Status &&
            editor.status !== TicketStatus.Fixed
              ? statusTitle
              : 'Сохранить'
          }
          onClose={close}
          onSubmit={submit}
          busy={save.isPending}
          disabled={Boolean(attachmentError)}
          error={attachmentError ?? formError ?? ticketSaveError(save.error)}
        >
          {editor.kind === TicketEditorKind.Details && (
            <>
              <Select
                id="details-software"
                name="softwareId"
                label="ПО проекта"
                options={softwareOptions}
                defaultValue={item.softwareId}
                required
              />
              <Textarea
                name="description"
                label="Описание бага"
                defaultValue={item.description}
                required
                maxLength={1000}
              />
              <Textarea
                name="steps"
                label="Шаги воспроизведения"
                defaultValue={item.steps}
                required
                maxLength={1000}
              />
              <div className={styles.attachmentEditor}>
                <div className={styles.attachmentRow}>
                  <input
                    ref={attachmentInput}
                    type="file"
                    accept=".png,.svg,.jpg,.jpeg"
                    hidden
                    onChange={(event) => {
                      const file = event.target.files?.[0];
                      if (file) {
                        save.reset();
                        focusNextAttachmentAction.current = true;
                        setAttachment(file);
                      }
                      event.target.value = '';
                    }}
                  />
                  {attachmentName ? (
                    <>
                      <span className={styles.attachmentName}>
                        {attachmentName}
                      </span>
                      <IconButton
                        ref={focusAttachmentAction}
                        aria-label="Удалить вложение"
                        title="Удалить вложение"
                        size="small"
                        disabled={save.isPending}
                        onClick={() => {
                          save.reset();
                          focusNextAttachmentAction.current = true;
                          setAttachment(item.attachmentName ? null : undefined);
                        }}
                      >
                        <X size={17} />
                      </IconButton>
                    </>
                  ) : (
                    <Button
                      ref={focusAttachmentAction}
                      variant="outlined"
                      startIcon={<Paperclip size={16} />}
                      disabled={save.isPending}
                      onClick={() => attachmentInput.current?.click()}
                    >
                      Добавить файл
                    </Button>
                  )}
                  {attachment === null && (
                    <span className={styles.attachmentName}>
                      Файл будет удалён
                    </span>
                  )}
                </div>
                <div className={styles.attachmentHint}>
                  PNG, SVG, JPG, JPEG · до 5 МБ
                </div>
              </div>
            </>
          )}
          {editor.kind === TicketEditorKind.Planning && (
            <>
              <Select
                id="ticket-assignee"
                name="assigneeId"
                label="Ответственный"
                options={[{ value: '', label: 'Не назначен' }, ...assignees]}
                defaultValue={item.assigneeId ?? ''}
              />
              <Select
                id="ticket-priority"
                name="priority"
                label="Приоритет"
                options={[
                  { value: '', label: 'Без приоритета' },
                  ...priorityOptions,
                ]}
                defaultValue={item.priority ?? ''}
              />
              <Input
                name="deadline"
                type="date"
                label="Дедлайн"
                defaultValue={item.deadline ?? ''}
                slotProps={{
                  inputLabel: { shrink: true },
                  htmlInput: { min: new Date().toISOString().slice(0, 10) },
                }}
              />
            </>
          )}
          {editor.kind === TicketEditorKind.Status &&
            (editor.status === TicketStatus.Fixed ? (
              <>
                <Input
                  name="mergeRequestUrl"
                  label="Ссылка на merge request"
                  type="url"
                  required
                  defaultValue={item.mergeRequestUrl ?? ''}
                  maxLength={2048}
                />
                <Input
                  name="releaseVersion"
                  label="Версия релиза"
                  required
                  defaultValue={item.releaseVersion ?? ''}
                  maxLength={100}
                />
              </>
            ) : (
              <div>
                Новый статус: <strong>{statusLabels[editor.status]}</strong>.
              </div>
            ))}
        </EditDialog>
      )}
    </div>
  );
};
