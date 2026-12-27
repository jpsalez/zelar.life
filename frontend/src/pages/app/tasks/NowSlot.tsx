import { useState } from 'react'
import type { Task } from '../../../api/records.ts'
import { isOpen } from '../records/recordData.ts'
import DoneCard from './DoneCard.tsx'
import NowCard from './NowCard.tsx'
import SkipPicker from './SkipPicker.tsx'
import type { DayRecording } from './useDayRecording.ts'

type NowSlotProps = {
  slot: string
  tasks: Task[]
  nextTime?: string
  recording: DayRecording
}

// O horário de agora: por fazer ou, por instantes, o que acabou de ser feito.
export default function NowSlot({
  slot,
  tasks,
  nextTime,
  recording,
}: NowSlotProps) {
  const [skipping, setSkipping] = useState<Task[]>([])
  const { last, locked, check, skip, undo, forgetLast } = recording

  if (last?.slot) {
    return (
      <DoneCard
        key={last.ids[0]}
        tasks={tasks.filter(({ status }) => status !== 'skipped')}
        nextTime={nextTime}
        onUndo={undo}
        onExpire={forgetLast}
      />
    )
  }
  return (
    <>
      <NowCard
        time={slot}
        tasks={tasks}
        locked={locked}
        onDone={(chosen) =>
          check(
            chosen,
            chosen.length === tasks.filter(isOpen).length ? slot : undefined,
          )
        }
        onSkip={(options) =>
          options.length === 1 ? skip(options[0]) : setSkipping(options)
        }
      />
      <SkipPicker
        tasks={skipping}
        onPick={skip}
        onClose={() => setSkipping([])}
      />
    </>
  )
}
