import { useState } from 'react'
import { Alert, Button, Card, Descriptions, Space, Tag, Typography, Upload, message } from 'antd'
import { FileSearchOutlined, InboxOutlined } from '@ant-design/icons'
import type { UploadFile } from 'antd'
import axios, { type AxiosInstance } from 'axios'

type OcrResult = {
  fileName: string
  documentType: string
  documentTypeConfidence: number
  pageCount: number
  extractedFields: Record<string, string | string[] | null>
  fullText: string
  reviewRequired: boolean
  engine: string
}

export default function DocumentOcrPanel({ client, selectedDocumentId }: { client: AxiosInstance; selectedDocumentId?: string | null }) {
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<OcrResult | null>(null)
  const [loading, setLoading] = useState(false)

  const recognize = async () => {
    if (!selectedDocumentId && !file) { message.warning('Chọn hồ sơ đã có tệp hoặc tải một tệp mới.'); return }
    const data = new FormData()
    if (file) data.append('file', file)
    setLoading(true)
    setResult(null)
    try {
      const response = selectedDocumentId && !file
        ? await client.post<OcrResult>('/documents/' + selectedDocumentId + '/ocr', undefined, { timeout: 180000 })
        : await client.post<OcrResult>('/documents/ocr', data, { headers: { 'Content-Type': 'multipart/form-data' }, timeout: 180000 })
      setResult(response.data)
      message.success('Đã nhận diện xong. Vui lòng kiểm tra từng trường dữ liệu.')
    } catch (error) {
      const detail = axios.isAxiosError(error) ? String((error.response?.data as { detail?: string; message?: string } | undefined)?.detail ?? (error.response?.data as { message?: string } | undefined)?.message ?? 'Không thể xử lý chứng từ') : 'Không thể xử lý chứng từ'
      message.error(detail)
    } finally { setLoading(false) }
  }

  const display = (value: string | string[] | null) => Array.isArray(value) ? value.join(', ') : value || 'Không nhận diện được'
  return <Card title={<Space><FileSearchOutlined />OCR chứng từ bằng AI</Space>} style={{ marginBottom: 16 }}>
    <Typography.Paragraph type="secondary">
      {selectedDocumentId
        ? 'Đang xử lý tệp đã lưu trong kho chứng từ. Kết quả OCR gắn với hồ sơ này trong phiên làm việc.'
        : 'Tải PDF hoặc ảnh Bill of Lading, Packing List, Cargo Manifest hay Commercial Invoice để nhận diện thử.'}
      {' '}AI chỉ trích xuất dữ liệu; nhân viên phải kiểm tra trước khi sử dụng.
    </Typography.Paragraph>
    {!selectedDocumentId && <Upload.Dragger accept=".pdf,.png,.jpg,.jpeg,.tif,.tiff" maxCount={1} beforeUpload={f => { setFile(f); setResult(null); return false }} onRemove={() => { setFile(null); setResult(null) }} fileList={file ? [{ uid: 'ocr-file', name: file.name, status: 'done' } as UploadFile] : []}>
      <p className="ant-upload-drag-icon"><InboxOutlined /></p>
      <p className="ant-upload-text">Nhấn hoặc kéo thả chứng từ vào đây</p>
      <p className="ant-upload-hint">PDF, PNG, JPG, TIFF · tối đa 20 MB · PDF tối đa 15 trang</p>
    </Upload.Dragger>}
    <Button type="primary" icon={<FileSearchOutlined />} onClick={() => void recognize()} loading={loading} disabled={!selectedDocumentId && !file} style={{ marginTop: 12 }}>
      {selectedDocumentId ? 'Phân tích tệp đã lưu' : 'Phân tích chứng từ'}
    </Button>
    {result && <>
      <Alert style={{ marginTop: 16 }} type="warning" showIcon message="Kết quả AI cần được nhân viên kiểm tra trước khi sử dụng." />
      <Descriptions bordered size="small" column={{ xs: 1, sm: 2 }} style={{ marginTop: 12 }}>
        <Descriptions.Item label="Tệp">{result.fileName}</Descriptions.Item>
        <Descriptions.Item label="Loại chứng từ"><Tag color="blue">{result.documentType}</Tag></Descriptions.Item>
        <Descriptions.Item label="Độ tin cậy phân loại">{Math.round(result.documentTypeConfidence * 100)}%</Descriptions.Item>
        <Descriptions.Item label="Số trang">{result.pageCount}</Descriptions.Item>
        {Object.entries(result.extractedFields).map(([key, value]) => <Descriptions.Item key={key} label={key}>{display(value)}</Descriptions.Item>)}
      </Descriptions>
      <Typography.Title level={5} style={{ marginTop: 16 }}>Văn bản OCR thô</Typography.Title>
      <pre style={{ whiteSpace: 'pre-wrap', maxHeight: 280, overflow: 'auto', background: '#f5f5f5', padding: 12, borderRadius: 8 }}>{result.fullText}</pre>
    </>}
  </Card>
}
