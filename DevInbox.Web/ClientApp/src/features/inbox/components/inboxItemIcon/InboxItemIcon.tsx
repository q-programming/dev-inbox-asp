import { InboxItemSummary, IntegrationType, ItemSource, ItemType } from "@api";
import ListItemIcon from "@mui/material/ListItemIcon";
import IntegrationIcon from "@shared/components/integrationIcon/IntegrationIcon";
import ItemTypeIcon, { hasItemTypeIcon } from "@shared/components/itemTypeIcon/ItemTypeIcon";
import { useMemo } from "react";

interface IInboxItemIcon {
    item: InboxItemSummary;
}

const InboxItemIcon = ({ item }: IInboxItemIcon) => {

    const integration = useMemo(() => {
        switch (item.sourceType) {
            case ItemSource.Ado:
                return IntegrationType.Ado;
            case ItemSource.Github:
                return IntegrationType.Github;
            case ItemSource.Note:
                return "note";
            default:
                return "";
        }
    }
    , [item.sourceType]);

    return (
        <ListItemIcon
            data-testid="inbox-item-icon"
            sx={{
                minWidth: 0,
                mt: 0.25,
            }}
        >
            {item.itemType !== ItemType.Note && hasItemTypeIcon(item.itemType) ? (
                <ItemTypeIcon itemType={item.itemType} size={16} />
            ) : (
                <IntegrationIcon
                    integration={integration}
                    size={16}
                />
            )}
        </ListItemIcon>
    );
};

export default InboxItemIcon;