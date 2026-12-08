import { useState, useRef, useEffect } from "react";
import {
  Button,
  FloatButton,
  Input,
  Popconfirm,
  Space,
  Spin,
  Tag,
  Tooltip,
  Typography,
  Upload,
  message,
} from "antd";
import {
  CloseOutlined,
  DeleteOutlined,
  PaperClipOutlined,
  SendOutlined,
} from "@ant-design/icons";
import { useNavigate } from "react-router-dom";
import axiosClient from "../../../../core/api/axiosClient";
import { AiCoreIcon } from "../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../constants/theme";
import { ChatbotMessageBubble } from "./ChatbotMessageBubble";

const { Text } = Typography;

const WELCOME_MESSAGE = {
  role: "ai",
  text: "Chào bạn! Mình là trợ lý RecruitInsight AI. Bạn có thể hỏi về việc làm đang mở, cách tối ưu CV hoặc đính kèm CV để mình góp ý ngay.",
};

const QUICK_PROMPTS = [
  "Gợi ý việc làm phù hợp cho tôi",
  "Cách viết CV dễ qua vòng sàng lọc AI",
  "Gợi ý câu hỏi phỏng vấn Backend",
];

export default function CandidateChatbot() {
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);

  const [sessionId] = useState(() => {
    let sid = localStorage.getItem("chatSessionId");
    if (!sid) {
      sid = "session_" + Math.random().toString(36).substring(2, 15);
      localStorage.setItem("chatSessionId", sid);
    }
    return sid;
  });

  const [messages, setMessages] = useState<{ role: string; text: string }[]>([]);
  const [input, setInput] = useState("");
  const [loading, setLoading] = useState(false);
  const messagesEndRef = useRef<HTMLDivElement>(null);

  const [fileList, setFileList] = useState<any[]>([]);
  const [selectedJobId, setSelectedJobId] = useState<string | null>(null);

  const [position, setPosition] = useState({ x: 0, y: 0 });
  const [isDragging, setIsDragging] = useState(false);
  const dragInfo = useRef({ startX: 0, startY: 0 });

  const [size, setSize] = useState({ width: 392, height: 580 });
  const [isResizing, setIsResizing] = useState(false);
  const resizeInfo = useRef({
    startWidth: 0,
    startHeight: 0,
    startX: 0,
    startY: 0,
    startPosX: 0,
    startPosY: 0,
  });

  useEffect(() => {
    try {
      const savedMsgs = localStorage.getItem(`chat_history_${sessionId}`);
      if (savedMsgs) {
        const parsed = JSON.parse(savedMsgs);
        if (Array.isArray(parsed) && parsed.length > 0) {
          setMessages(parsed);
          return;
        }
      }
    } catch {}
    setMessages([WELCOME_MESSAGE]);
  }, [sessionId]);

  useEffect(() => {
    if (open) {
      messagesEndRef.current?.scrollIntoView({ behavior: "smooth" });
    }
    if (messages.length > 0) {
      localStorage.setItem(`chat_history_${sessionId}`, JSON.stringify(messages));
    }
  }, [messages, open, sessionId]);

  const handleClearChat = () => {
    localStorage.removeItem(`chat_history_${sessionId}`);
    setMessages([WELCOME_MESSAGE]);
    setSelectedJobId(null);
    setFileList([]);
    message.success("Đã xóa lịch sử trò chuyện.");
  };

  useEffect(() => {
    const handleOpenChatbot = (event: any) => {
      setOpen(true);
      if (event.detail?.jobId) {
        setSelectedJobId(event.detail.jobId);
        setInput(
          `Hãy đánh giá mức độ phù hợp của CV đính kèm với vị trí ${event.detail.jobTitle || "này"}. Điểm mạnh, điểm yếu là gì và tôi nên cải thiện thế nào để trúng tuyển?`
        );
      }
    };
    window.addEventListener("open-chatbot", handleOpenChatbot);
    return () => window.removeEventListener("open-chatbot", handleOpenChatbot);
  }, []);

  useEffect(() => {
    const onMouseMove = (e: MouseEvent) => {
      if (isDragging) {
        setPosition({
          x: e.clientX - dragInfo.current.startX,
          y: e.clientY - dragInfo.current.startY,
        });
      } else if (isResizing) {
        const deltaX = e.clientX - resizeInfo.current.startX;
        const deltaY = e.clientY - resizeInfo.current.startY;
        const newWidth = Math.max(320, resizeInfo.current.startWidth + deltaX);
        const newHeight = Math.max(420, resizeInfo.current.startHeight + deltaY);
        setSize({ width: newWidth, height: newHeight });
        setPosition({
          x: resizeInfo.current.startPosX + (newWidth - resizeInfo.current.startWidth),
          y: resizeInfo.current.startPosY + (newHeight - resizeInfo.current.startHeight),
        });
      }
    };

    const onMouseUp = () => {
      setIsDragging(false);
      setIsResizing(false);
    };

    if (isDragging || isResizing) {
      document.addEventListener("mousemove", onMouseMove);
      document.addEventListener("mouseup", onMouseUp);
    }
    return () => {
      document.removeEventListener("mousemove", onMouseMove);
      document.removeEventListener("mouseup", onMouseUp);
    };
  }, [isDragging, isResizing]);

  const sendMessage = async (overridePrompt?: string) => {
    if (loading) return;
    const rawPrompt = overridePrompt !== undefined ? overridePrompt : input;
    if (!rawPrompt.trim() && fileList.length === 0) return;

    const userMsg = rawPrompt.trim() || "Hãy xem xét CV đính kèm của tôi.";
    const currentHistory = messages.filter((m) => m.role !== "system");
    const displayMsg =
      userMsg + (fileList.length > 0 ? `\n[Đính kèm tệp: ${fileList[0].name}]` : "");

    setMessages((prev) => [...prev, { role: "user", text: displayMsg }]);
    if (overridePrompt === undefined) setInput("");
    setLoading(true);

    try {
      const formData = new FormData();
      formData.append("SessionId", sessionId);
      formData.append("Prompt", userMsg);
      formData.append("HistoryJson", JSON.stringify(currentHistory));
      if (selectedJobId) formData.append("JobId", selectedJobId);
      if (fileList.length > 0) {
        formData.append("File", fileList[0].originFileObj || fileList[0]);
      }

      const res = await axiosClient.post("/Chatbot/chat", formData, {
        headers: { "Content-Type": "multipart/form-data" },
        timeout: 120000,
        skipAuthRedirect: true,
      });
      const replyText =
        typeof res.data?.reply === "string" && res.data.reply.trim()
          ? res.data.reply
          : "Trợ lý AI chưa thể phản hồi nội dung phù hợp lúc này. Vui lòng thử lại sau.";
      setMessages((prev) => [...prev, { role: "ai", text: replyText }]);
      setFileList([]);
    } catch (err: any) {
      const serverMsg =
        typeof err?.response?.data?.message === "string" && err.response.data.message.trim()
          ? err.response.data.message
          : null;
      setMessages((prev) => [
        ...prev,
        {
          role: "ai",
          text: serverMsg || "Chưa thể kết nối với trợ lý AI lúc này. Vui lòng thử lại sau.",
        },
      ]);
    } finally {
      setLoading(false);
    }
  };

  const uploadProps = {
    onRemove: () => setFileList([]),
    beforeUpload: (file: any) => {
      const ext = file.name.split(".").pop()?.toLowerCase();
      if (!ext || !["pdf", "docx", "png", "jpg", "jpeg", "webp"].includes(ext)) {
        message.error("Chỉ hỗ trợ CV dạng PDF, DOCX, PNG, JPG, JPEG hoặc WEBP.");
        return Upload.LIST_IGNORE;
      }
      if (file.size > 10 * 1024 * 1024) {
        message.error("Tệp CV không được vượt quá 10 MB.");
        return Upload.LIST_IGNORE;
      }
      setFileList([file]);
      return false;
    },
    fileList,
    accept: ".pdf,.docx,.png,.jpg,.jpeg,.webp",
    showUploadList: false,
  };

  return (
    <>
      <FloatButton
        icon={
          <div style={{ display: "flex", alignItems: "center", justifyContent: "center" }}>
            <AiCoreIcon size={24} />
          </div>
        }
        style={{
          right: 24,
          bottom: 24,
          width: 56,
          height: 56,
          background: appTheme.colors.surface,
          border: `1px solid ${appTheme.colors.border}`,
          boxShadow: appTheme.shadow.dropdown,
        }}
        onClick={() => setOpen((prev) => !prev)}
        tooltip="Trợ lý RecruitInsight AI"
        badge={{ dot: true, color: appTheme.colors.success }}
      />

      {open && (
        <div
          style={{
            position: "fixed",
            bottom: 94,
            right: 24,
            width: size.width,
            height: size.height,
            maxWidth: "calc(100vw - 32px)",
            maxHeight: "calc(100vh - 120px)",
            backgroundColor: appTheme.colors.surface,
            borderRadius: appTheme.radius.lg,
            border: `1px solid ${appTheme.colors.border}`,
            boxShadow: "0 16px 40px rgba(15, 23, 42, 0.14)",
            display: "flex",
            flexDirection: "column",
            zIndex: 1000,
            transform: `translate(${position.x}px, ${position.y}px)`,
            overflow: "hidden",
          }}
        >
          {/* Modern Dark Slate Header */}
          <div
            onMouseDown={(e) => {
              setIsDragging(true);
              dragInfo.current = { startX: e.clientX - position.x, startY: e.clientY - position.y };
            }}
            style={{
              padding: "14px 16px",
              backgroundColor: "#0F172A",
              color: "#FFFFFF",
              cursor: isDragging ? "grabbing" : "grab",
              display: "flex",
              alignItems: "center",
              justifyContent: "space-between",
              userSelect: "none",
            }}
          >
            <Space size={10}>
              <div
                style={{
                  width: 34,
                  height: 34,
                  borderRadius: appTheme.radius.sm,
                  background: "#FFFFFF",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                }}
              >
                <AiCoreIcon size={20} />
              </div>
              <div style={{ lineHeight: 1.25 }}>
                <Text strong style={{ fontSize: 14.5, color: "#FFFFFF", display: "block" }}>
                  Trợ lý RecruitInsight AI
                </Text>
                <Space size={5} style={{ fontSize: 11.5, color: "#94A3B8" }}>
                  <span
                    style={{
                      width: 7,
                      height: 7,
                      borderRadius: "50%",
                      background: appTheme.colors.success,
                      display: "inline-block",
                    }}
                  />
                  <span>Sẵn sàng hỗ trợ việc làm & CV</span>
                </Space>
              </div>
            </Space>

            <Space size={4} onMouseDown={(e) => e.stopPropagation()}>
              <Popconfirm
                title="Xóa toàn bộ lịch sử trò chuyện?"
                onConfirm={handleClearChat}
                okText="Xóa"
                cancelText="Hủy"
              >
                <Tooltip title="Xóa lịch sử">
                  <Button
                    type="text"
                    size="small"
                    icon={<DeleteOutlined style={{ color: "#94A3B8" }} />}
                  />
                </Tooltip>
              </Popconfirm>
              <Button
                type="text"
                size="small"
                icon={<CloseOutlined style={{ color: "#CBD5E1" }} />}
                onClick={() => setOpen(false)}
              />
            </Space>
          </div>

          {/* Messages Area */}
          <div
            className="custom-scrollbar"
            style={{ flex: 1, padding: 16, overflowY: "auto", background: appTheme.colors.background }}
          >
            {messages.map((msg, idx) => (
              <ChatbotMessageBubble
                key={idx}
                role={msg.role}
                text={msg.text}
                onNavigateInternal={(url) => {
                  navigate(url);
                  setOpen(false);
                }}
              />
            ))}

            {/* Quick Starter Prompts when fresh */}
            {messages.length === 1 && !loading && (
              <div style={{ display: "flex", flexWrap: "wrap", gap: 6, marginTop: 8, paddingLeft: 38 }}>
                {QUICK_PROMPTS.map((prompt) => (
                  <button
                    key={prompt}
                    type="button"
                    onClick={() => void sendMessage(prompt)}
                    style={{
                      border: `1px solid ${appTheme.colors.border}`,
                      background: appTheme.colors.surface,
                      color: appTheme.colors.textPrimary,
                      borderRadius: 999,
                      padding: "5px 12px",
                      fontSize: 12,
                      fontWeight: 500,
                      cursor: "pointer",
                    }}
                  >
                    {prompt}
                  </button>
                ))}
              </div>
            )}

            {loading && (
              <div style={{ display: "flex", gap: 8, marginBottom: 14, alignItems: "center" }}>
                <div
                  style={{
                    width: 30,
                    height: 30,
                    borderRadius: appTheme.radius.sm,
                    background: appTheme.colors.surface,
                    border: `1px solid ${appTheme.colors.border}`,
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                  }}
                >
                  <AiCoreIcon size={18} />
                </div>
                <div
                  style={{
                    padding: "9px 14px",
                    borderRadius: appTheme.radius.md,
                    background: appTheme.colors.surface,
                    border: `1px solid ${appTheme.colors.border}`,
                  }}
                >
                  <Spin size="small" />
                  <Text type="secondary" style={{ marginLeft: 8, fontSize: 13 }}>
                    Đang phân tích câu trả lời...
                  </Text>
                </div>
              </div>
            )}
            <div ref={messagesEndRef} />
          </div>

          {/* Modern Composer */}
          <div
            style={{
              padding: "12px 14px",
              borderTop: `1px solid ${appTheme.colors.border}`,
              background: appTheme.colors.surface,
            }}
          >
            {fileList.length > 0 && (
              <div style={{ marginBottom: 8 }}>
                <Tag
                  closable
                  onClose={() => setFileList([])}
                  icon={<PaperClipOutlined />}
                  color="blue"
                  style={{ margin: 0, borderRadius: appTheme.radius.sm }}
                >
                  {fileList[0].name}
                </Tag>
              </div>
            )}

            <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
              <Upload {...uploadProps}>
                <Tooltip title="Đính kèm CV (PDF, DOCX, ảnh)">
                  <Button icon={<PaperClipOutlined />} />
                </Tooltip>
              </Upload>
              <Input
                placeholder="Nhập câu hỏi hoặc đính kèm CV..."
                aria-label="Nhập câu hỏi cho trợ lý AI"
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onPressEnter={(e) => {
                  e.preventDefault();
                  void sendMessage();
                }}
                disabled={loading}
              />
              <Button
                type="primary"
                icon={<SendOutlined />}
                aria-label="Gửi tin nhắn"
                onClick={() => void sendMessage()}
                loading={loading}
                disabled={loading || (!input.trim() && fileList.length === 0)}
              />
            </div>
          </div>

          {/* Resize Handle */}
          <div
            onMouseDown={(e) => {
              e.stopPropagation();
              setIsResizing(true);
              resizeInfo.current = {
                startWidth: size.width,
                startHeight: size.height,
                startX: e.clientX,
                startY: e.clientY,
                startPosX: position.x,
                startPosY: position.y,
              };
            }}
            style={{
              position: "absolute",
              bottom: 0,
              right: 0,
              width: 14,
              height: 14,
              cursor: "se-resize",
              background: "linear-gradient(135deg, transparent 50%, #CBD5E1 50%)",
              zIndex: 10,
            }}
          />
        </div>
      )}
    </>
  );
}
