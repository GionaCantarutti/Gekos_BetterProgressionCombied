namespace GekosBetterProgression.Changes;

internal class ContainerChanges()
{
    public static bool Apply(Context context)
    {
        foreach (KeyValuePair<string, int[]> item in context.config.misc.containerSizeChanges.changes)
        {
            if (item.Value is not { Length: >= 2 })
            {
                context.logger.Warning($"Skipping container {item.Key}: its size must be [width, height]");
                continue;
            }

            foreach (var containerId in Utils.WithVariants(item.Key, context))
            {
                if (!context.tables.Templates.Items.TryGetValue(containerId, out var template))
                {
                    continue;
                }

                var containerProps = template.Properties?.Grids?.FirstOrDefault()?.Properties;

                if (containerProps is null)
                {
                    context.logger.Warning($"Could not acces properties of container: {containerId}");
                    continue;
                }

                containerProps.CellsH = item.Value[0];
                containerProps.CellsV = item.Value[1];
            }
        }

        return true;
    }
}