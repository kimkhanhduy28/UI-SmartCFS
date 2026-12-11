import { useState } from 'react'
import { Alert, Button, Card, Input, Space, Typography } from 'antd'
import { RobotOutlined, SendOutlined, UserOutlined } from '@ant-design/icons'
import axios, { type AxiosInstance } from 'axios'

type ChatMessage = { role: 'user' | 'assistant'; content: string }

export default function ChatbotPage({ client }: { client: AxiosInstance }) {
  const [messages, setMessages] = useState<ChatMessage[]>([
    { role: 'assistant', content: 'Xin chào! Tôi là trợ lý AI hỗ trợ nghiệp vụ kho CFS/LCL. Bạn có thể hỏi về quy trình nhập hàng, lưu kho, kiểm tra, xuất hàng và chứng từ. Hiện tại tôi chưa được cấp quyền truy vấn trực tiếp số liệu kho.' }
  ])
  const [input, setInput] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')

  const send = async () => {
    const message = input.trim()
    if (!message || loading) return
    setMessages(current => [...current, { role: 'user', content: message }])
    setInput('')
    setError('')
    setLoading(true)
    try {
      const { data } = await client.post<{ answer: string; model: string }>('/ai/chat', { message })
      setMessages(current => [...current, { role: 'assistant', content: data.answer }])
    } catch (e) {
      const detail = axios.isAxiosError(e)
        ? String((e.response?.data as { message?: string } | undefined)?.message ?? 'Không thể kết nối mô hình AI.')
        : 'Không thể kết nối mô hình AI.'
      setError(detail)
    } finally {
      setLoading(false)
    }
  }

  return <div style={{ maxWidth: 980, margin: '0 auto' }}>
    <Card
      title={<Space><RobotOutlined /><span>Trợ lý AI U&I Smart CFS</span></Space>}
      extra={<Typography.Text type="secondary">Ollama · Local LLM</Typography.Text>}
      styles={{ body: { padding: 16 } }}
    >
      <Alert
        type="info"
        showIcon
        message="Giai đoạn 1: Chatbot hội thoại"
        description="Chatbot đã kết nối API Ollama. Hiện có thể tư vấn nghiệp vụ tổng quát; chưa được kết nối dữ liệu MySQL nên không thể xác nhận tồn kho hoặc số liệu vận hành."
        style={{ marginBottom: 16 }}
      />
      <div style={{ minHeight: 360, maxHeight: 520, overflowY: 'auto', display: 'flex', flexDirection: 'column', gap: 12, padding: '8px 2px' }}>
        {messages.map((item, index) => <div key={index} style={{ alignSelf: item.role === 'user' ? 'flex-end' : 'flex-start', maxWidth: '85%', display: 'flex', gap: 8, flexDirection: item.role === 'user' ? 'row-reverse' : 'row' }}>
          <div style={{ width: 30, height: 30, flex: '0 0 30px', borderRadius: 15, background: item.role === 'user' ? '#e6f4ff' : '#f0f5ff', display: 'grid', placeItems: 'center' }}>
            {item.role === 'user' ? <UserOutlined /> : <RobotOutlined />}
          </div>
          <div style={{ padding: '10px 14px', borderRadius: 12, background: item.role === 'user' ? '#e6f4ff' : '#f5f5f5', whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
            {item.content}
          </div>
        </div>)}
        {loading && <Typography.Text type="secondary">AI đang suy nghĩ...</Typography.Text>}
      </div>
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 12 }} />}
      <Space.Compact style={{ width: '100%' }}>
        <Input
          value={input}
          onChange={event => setInput(event.target.value)}
          onPressEnter={() => void send()}
          placeholder="Nhập câu hỏi về nghiệp vụ kho CFS..."
          maxLength={4000}
          disabled={loading}
        />
        <Button type="primary" icon={<SendOutlined />} onClick={() => void send()} loading={loading} disabled={!input.trim()}>
          Gửi
        </Button>
      </Space.Compact>
    </Card>
  </div>
}
