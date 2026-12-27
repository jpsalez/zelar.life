const bold = (text: string) =>
  text.split(/\*\*(.+?)\*\*/g).map((part, index) =>
    // Os trechos ímpares são os que estavam entre asteriscos.
    index % 2 ? <strong key={index}>{part}</strong> : part,
  )

// Do markdown, o assistente só usa o negrito e as linhas com "- ".
export default function ReplyText({ text }: { text: string }) {
  const blocks = text.match(/(^- .*\n?)+|(^(?!- ).*\n?)+/gm) ?? []
  return blocks.map((block, index) => {
    if (!block.startsWith('- ')) {
      return <p key={index}>{bold(block.trim())}</p>
    }
    return (
      <ul key={index}>
        {block
          .trimEnd()
          .split('\n')
          .map((line, item) => (
            <li key={item}>{bold(line.slice(2))}</li>
          ))}
      </ul>
    )
  })
}
