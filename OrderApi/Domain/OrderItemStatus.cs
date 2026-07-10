namespace OrderApi.Domain;

public enum OrderItemStatus
{
    ORDER_PLACED = 1,
    PREPARING = 2,
    SHIPMENT = 3,
    ORDER_DISPATCH = 4,
    PLAN = 5,
    INTRANSIT = 6,
    POD = 7,
    COMPLETE = 8,
    CANCEL = 9,
    REJECT = 10,
    SHIPMENT_PARTIAL = 11
}
