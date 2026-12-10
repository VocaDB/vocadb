#nullable disable

using FluentNHibernate.Conventions;
using FluentNHibernate.Conventions.Instances;
using VocaDb.Model.Service;

namespace VocaDb.Model.Mapping;

public class ClassConventions : IClassConvention, IIdConvention, IReferenceConvention, IPropertyConvention, IHasManyConvention
{
	public static string EscapeColumn(string col) => $"[{col}]";

	public void Apply(IClassInstance instance)
	{
		instance.Cache.ReadWrite();
		instance.Schema(DatabaseConfiguration.DefaultSchema);
		instance.Table(instance.EntityType.Name + "s");
	}

	public void Apply(IIdentityInstance instance)
	{
		instance.Column("Id");
		if (instance.Type == typeof(int) || instance.Type == typeof(long))
		{
			instance.GeneratedBy.Identity();
		}
		else
		{
			instance.GeneratedBy.Assigned();
		}
	}

	public void Apply(IManyToOneInstance instance)
	{
		instance.Column(EscapeColumn(instance.Name));
	}

	public void Apply(IPropertyInstance instance)
	{
		instance.Column(EscapeColumn(instance.Name));
	}

	public void Apply(IOneToManyCollectionInstance instance)
	{
		instance.Key.Column(EscapeColumn(instance.Key.EntityType.Name));
		//instance.LazyLoad(); // TODO: profile this
	}
}
