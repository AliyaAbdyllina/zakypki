const delay = (milliseconds = 500) =>
  new Promise((resolve) => setTimeout(resolve, milliseconds))

const tickets = [
  {
    id: 1,
    number: 'ЗК-101',
    title: 'Закупка алюминиевого листа',
    materialId: 2,
    description: 'Лист для партии кастрюль на следующий месяц',
    assigneeUserId: null,
    status: 'New',
  },
  {
    id: 2,
    number: 'ЗК-102',
    title: 'Закупка стального листа',
    materialId: 1,
    description: 'Лист для производства крышек',
    assigneeUserId: 5,
    status: 'InProgress',
  },
]

let forceServerError = false

export function setMockServerErrorForTest(enabled) {
  forceServerError = Boolean(enabled)
}

export async function mockGetTickets() {
  await delay()
  return { ok: true, status: 200, data: tickets.map((ticket) => ({ ...ticket })) }
}

export async function mockCreateTicket(body) {
  await delay()

  if (forceServerError) {
    return {
      ok: false,
      status: 500,
      data: { message: 'Внутренняя ошибка mock-сервера.' },
    }
  }

  const title = typeof body?.title === 'string' ? body.title.trim() : ''
  if (title.length < 5) {
    return {
      ok: false,
      status: 400,
      data: {
        message: 'Проверьте введённые данные.',
        errors: { title: 'Заголовок должен содержать не менее 5 символов.' },
      },
    }
  }

  const usedIds = new Set(tickets.map(({ id }) => id))
  let id = 1
  while (usedIds.has(id)) id += 1

  const usedNumbers = new Set(tickets.map(({ number }) => number))
  const suffixes = tickets
    .map(({ number }) => /^ЗК-(\d+)$/.exec(number)?.[1])
    .filter(Boolean)
    .map(Number)
  let sequence = Math.max(100, ...suffixes) + 1
  while (usedNumbers.has(`ЗК-${sequence}`)) sequence += 1

  const ticket = {
    id,
    number: `ЗК-${sequence}`,
    title,
    materialId: body.materialId,
    description: body.description,
    assigneeUserId: null,
    status: 'New',
  }
  tickets.push(ticket)

  return { ok: true, status: 201, data: { ...ticket } }
}
