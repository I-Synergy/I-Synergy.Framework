using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

[TestClass]
public class DataReaderExtensionsTests
{
    public sealed class Person
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public DayOfWeek Day { get; set; }
    }

    [TestMethod]
    public void MapToList_MatchingColumns_MapsEachRowToAnObject()
    {
        using var table = CreatePeopleTable();
        table.Rows.Add(1, "Ada", (int)DayOfWeek.Monday);
        table.Rows.Add(2, "Grace", (int)DayOfWeek.Friday);
        using var reader = table.CreateDataReader();

        var people = reader.MapToList<Person>();

        Assert.HasCount(2, people);
        Assert.AreEqual(1, people[0].Id);
        Assert.AreEqual("Ada", people[0].Name);
        Assert.AreEqual(2, people[1].Id);
        Assert.AreEqual("Grace", people[1].Name);
    }

    [TestMethod]
    public void MapToList_EnumColumn_AssignsEnumValue()
    {
        using var table = CreatePeopleTable();
        table.Rows.Add(1, "Ada", (int)DayOfWeek.Friday);
        using var reader = table.CreateDataReader();

        var people = reader.MapToList<Person>();

        Assert.AreEqual(DayOfWeek.Friday, people[0].Day);
    }

    [TestMethod]
    public void MapToList_NullColumnValue_LeavesPropertyAtDefault()
    {
        using var table = CreatePeopleTable();
        table.Rows.Add(7, DBNull.Value, (int)DayOfWeek.Sunday);
        using var reader = table.CreateDataReader();

        var people = reader.MapToList<Person>();

        Assert.AreEqual(7, people[0].Id);
        Assert.IsNull(people[0].Name);
    }

    [TestMethod]
    public void MapToList_NoRows_ReturnsEmptyList()
    {
        using var table = CreatePeopleTable();
        using var reader = table.CreateDataReader();

        var people = reader.MapToList<Person>();

        Assert.IsEmpty(people);
    }

    [TestMethod]
    public void IsDBNull_NullColumnValue_ReturnsTrue()
    {
        using var table = CreatePeopleTable();
        table.Rows.Add(1, DBNull.Value, (int)DayOfWeek.Monday);
        using var reader = table.CreateDataReader();
        reader.Read();

        Assert.IsTrue(reader.IsDBNull("Name"));
    }

    [TestMethod]
    public void IsDBNull_ColumnWithValue_ReturnsFalse()
    {
        using var table = CreatePeopleTable();
        table.Rows.Add(1, "Ada", (int)DayOfWeek.Monday);
        using var reader = table.CreateDataReader();
        reader.Read();

        Assert.IsFalse(reader.IsDBNull("Name"));
    }

    private static DataTable CreatePeopleTable()
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Day", typeof(int));
        return table;
    }
}
