import { ChevronRight } from 'lucide-react'
import { useCallback, useState } from 'react'
import {
  cancelInvitation,
  getUpcomingShifts,
  type Invitation,
  listInvitations,
  listMembers,
  type Member,
  resendInvitation,
} from '../../../api/people.ts'
import { getSchedule } from '../../../api/schedule.ts'
import Avatar from '../../../components/Avatar.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { addDays, todayISO } from '../../../utils/date.ts'
import { initials } from '../../../utils/initials.ts'
import PlanActions from '../plan/PlanActions.tsx'
import workspace from '../Workspace.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Care.module.css'
import { describePresence, formatShift, relationLabel } from './format.ts'
import InvitationRow from './InvitationRow.tsx'
import Invite from './Invite.tsx'
import InviteReady from './InviteReady.tsx'
import MemberDetail from './MemberDetail.tsx'
import PageHead from './PageHead.tsx'
import patientStyles from './Patient.module.css'
import { useLoad } from './useLoad.ts'

const INVITE_LABEL = 'Convidar pessoa'

export default function CarePage() {
  const { patient } = useAppContext()
  const canEdit = patient.role === 'responsible'
  const isDesktop = useIsDesktop()
  const [inviting, setInviting] = useState(false)
  const load = useCallback(() => {
    const today = todayISO()
    return Promise.all([
      listMembers(patient.id),
      canEdit ? listInvitations(patient.id) : [],
      getUpcomingShifts(patient.id),
      // Desde ontem, por causa do turno que atravessa a noite.
      getSchedule(patient.id, addDays(today, -1), addDays(today, 1)),
    ]).then(([members, invitations, shifts, schedule]) => ({
      members,
      invitations,
      shifts,
      current: schedule.shifts.filter(({ status }) => status === 'in_progress'),
    }))
  }, [patient.id, canEdit])
  const { data, failed, reload } = useLoad(load)
  const [selected, setSelected] = useState<string | null>(null)
  // O convite recém-criado ou reenviado, à espera de ser mandado.
  const [ready, setReady] = useState<Invitation | null>(null)

  const head = (
    <PageHead
      title="Família e cuidadores"
      addLabel={canEdit ? INVITE_LABEL : undefined}
      onAdd={() => setInviting(true)}
    />
  )

  if (failed || !data) {
    return (
      <div className={patientStyles.page}>
        {head}
        {failed ? (
          <StatusMessage
            kind="error"
            message="Não deu para carregar a equipe."
            onRetry={reload}
          />
        ) : (
          <StatusMessage kind="loading" message="Carregando a equipe…" />
        )}
      </div>
    )
  }

  const { members, invitations, shifts, current } = data
  // Todo familiar é cuidador; o outro grupo é o dos profissionais.
  const family = members.filter(({ roles }) => roles.includes('family'))
  const groups = [
    { title: 'Família', people: family },
    {
      title: 'Profissionais',
      people: members.filter((person) => !family.includes(person)),
    },
  ].filter(({ people }) => people.length > 0)
  // No computador a primeira pessoa já vem aberta.
  const member =
    members.find(({ id }) => id === selected) ??
    (isDesktop ? groups[0]?.people[0] : undefined)

  const onShift = (person: Member) =>
    current.find(({ caregiver }) => caregiver.id === person.id)
  const describe = (person: Member) =>
    [
      relationLabel(person.roles, person.relation),
      describePresence(person.roles, onShift(person), shifts[person.id]?.[0]),
    ]
      .filter(Boolean)
      .join(', ')
  const face = (person: Member) =>
    `${styles.face} ${onShift(person) ? styles.onShift : ''}`

  const detail = member && (
    <MemberDetail
      key={member.id}
      member={member}
      team={members}
      // Cuidador não vê os plantões dos outros.
      shifts={(shifts[member.id] ?? []).map(formatShift)}
      showShifts={
        member.isYou || patient.roles.some((role) => role !== 'caregiver')
      }
      onChanged={() => {
        if (!isDesktop) setSelected(null)
        reload()
      }}
    />
  )

  return (
    <div className={patientStyles.page}>
      {head}
      <div className={workspace.workspace}>
        <div className={`${workspace.list} ${styles.column}`}>
          {groups.map(({ title, people }) => (
            <section key={title}>
              <h2 className={styles.group}>{title}</h2>
              <ul
                className={`card ${styles.team}`}
                aria-label={`${title} na equipe de ${patient.name}`}
              >
                {people.map((person) => (
                  <li key={person.id}>
                    <button
                      type="button"
                      className={styles.person}
                      aria-current={
                        isDesktop && person === member ? 'true' : undefined
                      }
                      onClick={() => setSelected(person.id)}
                    >
                      <Avatar
                        label={initials(person.name)}
                        className={face(person)}
                      />
                      <span className={styles.text}>
                        <strong>
                          {person.name}
                          {person.isYou && ', você'}
                        </strong>
                        <span>{describe(person)}</span>
                      </span>
                      <ChevronRight size={20} aria-hidden />
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          ))}

          {members.length === 1 && canEdit && invitations.length === 0 && (
            <p className={patientStyles.soft}>Convide quem ajuda no cuidado.</p>
          )}
          {invitations.map((invitation) => (
            <InvitationRow
              key={invitation.id}
              invitation={invitation}
              onResend={async () => {
                const sent = await resendInvitation(patient.id, invitation.id)
                reload()
                setReady(sent)
              }}
              onCancel={async () => {
                await cancelInvitation(patient.id, invitation.id)
                reload()
              }}
            />
          ))}
          {!canEdit && (
            <p className={patientStyles.soft}>
              Só quem organiza o cuidado convida e remove pessoas.
            </p>
          )}
        </div>

        {isDesktop && member && (
          <section
            key={member.id}
            className={workspace.detail}
            aria-label={member.name}
          >
            <div className={styles.identity}>
              <Avatar label={initials(member.name)} className={face(member)} />
              <div>
                <h2>{member.name}</h2>
                <p>{describe(member)}</p>
              </div>
            </div>
            {detail}
          </section>
        )}
      </div>

      {!isDesktop && (
        <Sheet
          open={member !== undefined}
          eyebrow={member && describe(member)}
          title={member?.name ?? ''}
          onClose={() => setSelected(null)}
        >
          {detail}
        </Sheet>
      )}

      <Sheet
        open={inviting}
        size="form"
        title={INVITE_LABEL}
        onClose={() => setInviting(false)}
      >
        {inviting && (
          <Invite
            onCreated={(invitation) => {
              setInviting(false)
              setReady(invitation)
              reload()
            }}
          />
        )}
      </Sheet>
      {ready && (
        <InviteReady invitation={ready} onClose={() => setReady(null)} />
      )}
      <PlanActions
        addLabel={canEdit ? INVITE_LABEL : undefined}
        onAdd={() => setInviting(true)}
      />
    </div>
  )
}
