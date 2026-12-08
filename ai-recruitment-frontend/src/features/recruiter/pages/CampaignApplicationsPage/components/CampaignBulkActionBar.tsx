import {
  CheckCircleOutlined,
  CloseCircleOutlined,
  CloseOutlined,
  DownloadOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import { Button, Card, Col, Dropdown, Row, Space, Typography } from "antd";
import type { MenuProps } from "antd";
import { appTheme } from "../../../../../constants/theme";

const { Text } = Typography;

type CampaignBulkActionBarProps = {
  selectedCount: number;
  selectionMode: boolean;
  canCompare: boolean;
  bulkSubmitting: boolean;
  onClearSelection: () => void;
  onCancelSelectionMode: () => void;
  onCompare: () => void;
  onBulkStatusChange: (status: string) => void;
  onOpenBulkReject: () => void;
  onExportSelectedCsv: () => void;
};

export function CampaignBulkActionBar({
  selectedCount,
  selectionMode,
  canCompare,
  bulkSubmitting,
  onClearSelection,
  onCancelSelectionMode,
  onCompare,
  onBulkStatusChange,
  onOpenBulkReject,
  onExportSelectedCsv,
}: CampaignBulkActionBarProps) {
  if (!selectionMode && selectedCount === 0) return null;

  const statusMenuItems: MenuProps["items"] = [
    { key: "Reviewing", label: "Chuyển sang Đang xem xét" },
    { key: "Shortlisted", label: "Chuyển sang Vào vòng tiếp (Shortlisted)" },
    { key: "Offer", label: "Chuyển sang Đề nghị nhận việc (Offer)" },
  ];

  return (
    <Card
      size="small"
      style={{
        marginBottom: 16,
        border: `1px solid ${appTheme.colors.primary}`,
        borderRadius: appTheme.radius.md,
        background: appTheme.colors.primarySoft,
      }}
    >
      <Row gutter={[12, 12]} align="middle" justify="space-between">
        <Col xs={24} md={7}>
          <Text strong style={{ color: appTheme.colors.textPrimary }}>
            {selectionMode
              ? `Chế độ so sánh: Đã chọn ${selectedCount}/4 ứng viên`
              : `Đã chọn ${selectedCount} ứng viên`}
          </Text>
        </Col>
        <Col xs={24} md={17} style={{ textAlign: "right" }}>
          <Space wrap style={{ justifyContent: "flex-end", width: "100%" }}>
            {!selectionMode && (
              <>
                <Dropdown
                  menu={{
                    items: statusMenuItems,
                    onClick: ({ key }) => onBulkStatusChange(String(key)),
                  }}
                  disabled={selectedCount === 0 || bulkSubmitting}
                >
                  <Button
                    type="primary"
                    icon={<CheckCircleOutlined />}
                    loading={bulkSubmitting}
                    style={{ borderRadius: appTheme.radius.sm }}
                  >
                    Đổi trạng thái hàng loạt
                  </Button>
                </Dropdown>

                <Button
                  danger
                  icon={<CloseCircleOutlined />}
                  disabled={selectedCount === 0 || bulkSubmitting}
                  onClick={onOpenBulkReject}
                  style={{ borderRadius: appTheme.radius.sm }}
                >
                  Từ chối hàng loạt
                </Button>

                <Button
                  icon={<DownloadOutlined />}
                  disabled={selectedCount === 0}
                  onClick={onExportSelectedCsv}
                  style={{ borderRadius: appTheme.radius.sm }}
                >
                  Xuất CSV ({selectedCount})
                </Button>
              </>
            )}

            {(selectionMode || canCompare) && (
              <Button
                type={selectionMode ? "primary" : "default"}
                icon={<TeamOutlined />}
                disabled={!canCompare}
                onClick={onCompare}
                style={{ borderRadius: appTheme.radius.sm }}
              >
                So sánh ({selectedCount})
              </Button>
            )}

            <Button
              disabled={selectedCount === 0}
              onClick={onClearSelection}
              style={{ borderRadius: appTheme.radius.sm }}
            >
              Bỏ chọn
            </Button>

            {selectionMode && (
              <Button
                icon={<CloseOutlined />}
                onClick={onCancelSelectionMode}
                style={{ borderRadius: appTheme.radius.sm }}
              >
                Thoát so sánh
              </Button>
            )}
          </Space>
        </Col>
      </Row>
    </Card>
  );
}
