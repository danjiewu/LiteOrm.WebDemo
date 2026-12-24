using System.ComponentModel;
using LiteOrm.Common;

namespace LiteOrm.WebDemo.Models;

[DisplayName("产品")]
[Description("产品表")]
[Table("DemoProducts")]
public class DemoProduct : ObjectBase
{
    [DisplayName("编号")]
    [Description("产品编号")]
    [Column("Id", IsPrimaryKey = true, IsIdentity = true)]
    public int Id { get; set; }

    [DisplayName("SKU")]
    [Description("SKU 编码")]
    [Column("Sku")]
    public string Sku { get; set; } = string.Empty;

    [DisplayName("名称")]
    [Description("产品名称")]
    [Column("Name")]
    public string Name { get; set; } = string.Empty;

    [DisplayName("分类")]
    [Description("产品分类")]
    [Column("Category")]
    public string Category { get; set; } = string.Empty;

    [DisplayName("单价")]
    [Description("单价")]
    [Column("UnitPrice")]
    public decimal UnitPrice { get; set; }

    [DisplayName("库存数量")]
    [Description("库存数量")]
    [Column("StockQuantity")]
    public int StockQuantity { get; set; }

    [DisplayName("是否启用")]
    [Description("是否启用")]
    [Column("IsActive")]
    public bool IsActive { get; set; }

    [DisplayName("发布时间")]
    [Description("发布时间")]
    [Column("PublishedTime")]
    public DateTime PublishedTime { get; set; }
}
