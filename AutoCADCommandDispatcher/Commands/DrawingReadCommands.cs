using AutoCADCommandModel;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandDispatcher.Commands
{
    public sealed class GetLayoutsCommand : IAutoCadCommand
    {
        public string Method => "autocad.getLayouts";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var currentLayout = LayoutManager.Current?.CurrentLayout;
            return DrawingQuery.AllSpaces(database)
                .Select(space => Describe(space, currentLayout, transaction))
                .ToList();
        }

        private static object Describe(SpaceInfo space, string currentLayout, Transaction transaction)
        {
            var layout = space.Layout;
            var viewports = new List<object>();
            if (!space.IsModel)
            {
                foreach (ObjectId id in layout.GetViewports())
                {
                    if (transaction.GetObject(id, OpenMode.ForRead, false) is Viewport viewport
                        && !viewport.IsErased
                        && viewport.Number != 1)
                    {
                        viewports.Add(DrawingQuery.DescribeViewport(viewport));
                    }
                }
            }

            return new
            {
                name = space.Name,
                tabOrder = space.TabOrder,
                isModel = space.IsModel,
                isCurrent = string.Equals(space.Name, currentLayout, StringComparison.OrdinalIgnoreCase),
                blockHandle = space.BlockId.Handle.ToString().ToUpperInvariant(),
                limits = new
                {
                    min = DrawingQuery.Point(layout.Limits.MinPoint),
                    max = DrawingQuery.Point(layout.Limits.MaxPoint)
                },
                plot = DescribePlot(layout),
                viewports
            };
        }

        private static object DescribePlot(PlotSettings settings)
        {
            var margins = settings.PlotPaperMargins;
            double numerator;
            double denominator;
            if (settings.UseStandardScale)
            {
                numerator = settings.StdScale;
                denominator = 1;
            }
            else
            {
                numerator = settings.CustomPrintScale.Numerator;
                denominator = settings.CustomPrintScale.Denominator;
            }

            return new
            {
                plotter = settings.PlotConfigurationName,
                media = settings.CanonicalMediaName,
                paperUnits = settings.PlotPaperUnits.ToString(),
                paperSize = new
                {
                    width = DrawingQuery.Round(settings.PlotPaperSize.X),
                    height = DrawingQuery.Round(settings.PlotPaperSize.Y)
                },
                margins = new
                {
                    left = DrawingQuery.Round(margins.MinPoint.X),
                    bottom = DrawingQuery.Round(margins.MinPoint.Y),
                    right = DrawingQuery.Round(margins.MaxPoint.X),
                    top = DrawingQuery.Round(margins.MaxPoint.Y)
                },
                rotation = RotationDegrees(settings.PlotRotation),
                plotOrigin = DrawingQuery.Point(settings.PlotOrigin),
                plotType = settings.PlotType.ToString(),
                plotCentered = settings.PlotCentered,
                scale = new
                {
                    standard = settings.UseStandardScale,
                    numerator = DrawingQuery.Round(numerator),
                    denominator = DrawingQuery.Round(denominator)
                }
            };
        }

        private static int RotationDegrees(PlotRotation rotation)
        {
            switch (rotation)
            {
                case PlotRotation.Degrees090:
                    return 90;
                case PlotRotation.Degrees180:
                    return 180;
                case PlotRotation.Degrees270:
                    return 270;
                default:
                    return 0;
            }
        }
    }

    public sealed class QueryEntitiesCommand : IAutoCadCommand
    {
        private const int MaxTextLength = 200;

        public string Method => "autocad.queryEntities";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = QueryEntitiesParameters.Parse(parameters);
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var items = new List<object>();
            var total = 0;

            foreach (var space in DrawingQuery.ResolveSpaces(database, parsed.Layout))
            {
                var record = (BlockTableRecord)transaction.GetObject(space.BlockId, OpenMode.ForRead);
                foreach (var entity in DrawingQuery.Entities(record, transaction))
                {
                    var dxfName = DrawingQuery.DxfName(entity);
                    if (!parsed.MatchesType(dxfName) || !parsed.MatchesLayer(entity.Layer))
                    {
                        continue;
                    }

                    var extents = DrawingQuery.TryExtents(entity);
                    if (parsed.Bounds != null
                        && (!extents.HasValue || !parsed.Bounds.Intersects(DrawingQuery.ToBounds2d(extents.Value))))
                    {
                        continue;
                    }

                    var texts = Texts(entity, transaction);
                    if (parsed.Text != null && !texts.Any(parsed.Text.IsMatch))
                    {
                        continue;
                    }

                    total++;
                    if (total <= parsed.Offset || items.Count >= parsed.Limit)
                    {
                        continue;
                    }

                    var reference = entity as BlockReference;
                    items.Add(new
                    {
                        handle = DrawingQuery.HandleOf(entity),
                        dxfName,
                        layer = entity.Layer,
                        layout = space.Name,
                        bounds = DrawingQuery.Bounds(extents),
                        text = texts.Count == 0 ? null : DrawingQuery.Truncate(string.Join("; ", texts), MaxTextLength),
                        blockName = reference == null ? null : DrawingQuery.EffectiveName(reference, transaction)
                    });
                }
            }

            var next = parsed.Offset + items.Count;
            return new
            {
                total,
                offset = parsed.Offset,
                nextOffset = next < total ? (int?)next : null,
                items
            };
        }

        private static List<string> Texts(Entity entity, Transaction transaction)
        {
            if (entity is BlockReference reference)
            {
                return DrawingQuery.Attributes(reference, transaction)
                    .Select(DrawingQuery.AttributeText)
                    .Where(text => !string.IsNullOrEmpty(text))
                    .ToList();
            }

            var own = DrawingQuery.TextOf(entity);
            return own == null ? new List<string>() : new List<string> { own };
        }
    }

    public sealed class GetEntityCommand : IAutoCadCommand
    {
        public string Method => "autocad.getEntity";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = EntityHandleParameters.Parse(parameters);
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var entity = DrawingEdit.OpenEntity(database, parsed.Handle, OpenMode.ForRead);

            var result = new JObject
            {
                ["handle"] = DrawingQuery.HandleOf(entity),
                ["dxfName"] = DrawingQuery.DxfName(entity),
                ["layer"] = entity.Layer,
                ["colorIndex"] = entity.Color.ColorIndex,
                ["linetype"] = entity.Linetype,
                ["bounds"] = ToToken(DrawingQuery.Bounds(DrawingQuery.TryExtents(entity))),
                ["owner"] = ToToken(DrawingQuery.Owner(entity, transaction))
            };

            var details = Details(entity, transaction);
            if (details != null)
            {
                result.Merge(JObject.FromObject(details));
            }

            return result;
        }

        private static JToken ToToken(object value)
        {
            return value == null ? JValue.CreateNull() : JToken.FromObject(value);
        }

        private static object Details(Entity entity, Transaction transaction)
        {
            switch (entity)
            {
                case Line line:
                    return new
                    {
                        start = DrawingQuery.Point(line.StartPoint),
                        end = DrawingQuery.Point(line.EndPoint),
                        length = DrawingQuery.Round(line.Length)
                    };
                case Arc arc:
                    return new
                    {
                        center = DrawingQuery.Point(arc.Center),
                        radius = DrawingQuery.Round(arc.Radius),
                        startAngle = DrawingQuery.Round(arc.StartAngle),
                        endAngle = DrawingQuery.Round(arc.EndAngle)
                    };
                case Circle circle:
                    return new { center = DrawingQuery.Point(circle.Center), radius = DrawingQuery.Round(circle.Radius) };
                case Polyline polyline:
                    return DescribePolyline(polyline);
                case AttributeReference attribute:
                    return new
                    {
                        tag = attribute.Tag,
                        text = DrawingQuery.AttributeText(attribute),
                        invisible = attribute.Invisible,
                        position = DrawingQuery.Point(attribute.Position),
                        height = DrawingQuery.Round(attribute.Height),
                        rotation = DrawingQuery.Round(attribute.Rotation)
                    };
                case DBText text:
                    return new
                    {
                        text = text.TextString,
                        position = DrawingQuery.Point(text.Position),
                        alignmentPoint = DrawingQuery.Point(text.AlignmentPoint),
                        height = DrawingQuery.Round(text.Height),
                        rotation = DrawingQuery.Round(text.Rotation),
                        widthFactor = DrawingQuery.Round(text.WidthFactor),
                        style = text.TextStyleName,
                        horizontalMode = text.HorizontalMode.ToString(),
                        verticalMode = text.VerticalMode.ToString()
                    };
                case MText mtext:
                    return new
                    {
                        text = mtext.Text,
                        contents = mtext.Contents,
                        location = DrawingQuery.Point(mtext.Location),
                        height = DrawingQuery.Round(mtext.TextHeight),
                        width = DrawingQuery.Round(mtext.Width),
                        rotation = DrawingQuery.Round(mtext.Rotation),
                        attachment = mtext.Attachment.ToString(),
                        style = mtext.TextStyleName
                    };
                case Dimension dimension:
                    return DescribeDimension(dimension);
                case BlockReference reference:
                    return DescribeReference(reference, transaction);
                case Viewport viewport:
                    return DrawingQuery.DescribeViewport(viewport);
                case MLeader leader:
                    return new { text = DrawingQuery.LeaderText(leader) };
                default:
                    return null;
            }
        }

        private static object DescribePolyline(Polyline polyline)
        {
            var vertices = new List<object>(polyline.NumberOfVertices);
            for (var i = 0; i < polyline.NumberOfVertices; i++)
            {
                var point = polyline.GetPoint2dAt(i);
                vertices.Add(new
                {
                    x = DrawingQuery.Round(point.X),
                    y = DrawingQuery.Round(point.Y),
                    bulge = DrawingQuery.Round(polyline.GetBulgeAt(i))
                });
            }

            return new
            {
                closed = polyline.Closed,
                elevation = DrawingQuery.Round(polyline.Elevation),
                vertices
            };
        }

        private static object DescribeDimension(Dimension dimension)
        {
            var common = new JObject
            {
                ["kind"] = DimensionKind(dimension),
                ["measurement"] = DrawingQuery.Round(dimension.Measurement),
                ["text"] = DrawingQuery.DimensionText(dimension),
                ["textOverride"] = dimension.DimensionText ?? "",
                ["textPosition"] = JToken.FromObject(DrawingQuery.Point(dimension.TextPosition)),
                ["dimStyle"] = dimension.DimensionStyleName
            };

            switch (dimension)
            {
                case RotatedDimension rotated:
                    common["xLine1Point"] = JToken.FromObject(DrawingQuery.Point(rotated.XLine1Point));
                    common["xLine2Point"] = JToken.FromObject(DrawingQuery.Point(rotated.XLine2Point));
                    common["dimLinePoint"] = JToken.FromObject(DrawingQuery.Point(rotated.DimLinePoint));
                    common["rotation"] = DrawingQuery.Round(rotated.Rotation);
                    break;
                case AlignedDimension aligned:
                    common["xLine1Point"] = JToken.FromObject(DrawingQuery.Point(aligned.XLine1Point));
                    common["xLine2Point"] = JToken.FromObject(DrawingQuery.Point(aligned.XLine2Point));
                    common["dimLinePoint"] = JToken.FromObject(DrawingQuery.Point(aligned.DimLinePoint));
                    break;
            }

            return common;
        }

        private static string DimensionKind(Dimension dimension)
        {
            switch (dimension)
            {
                case RotatedDimension _:
                    return "rotated";
                case AlignedDimension _:
                    return "aligned";
                case LineAngularDimension2 _:
                case Point3AngularDimension _:
                    return "angular";
                case RadialDimension _:
                    return "radial";
                case DiametricDimension _:
                    return "diametric";
                case OrdinateDimension _:
                    return "ordinate";
                default:
                    return "other";
            }
        }

        private static object DescribeReference(BlockReference reference, Transaction transaction)
        {
            var attributes = DrawingQuery.Attributes(reference, transaction)
                .Select(attribute => new
                {
                    handle = DrawingQuery.HandleOf(attribute),
                    tag = attribute.Tag,
                    text = DrawingQuery.AttributeText(attribute),
                    invisible = attribute.Invisible
                })
                .ToList();

            var dynamicProperties = new List<object>();
            if (reference.IsDynamicBlock)
            {
                foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
                {
                    dynamicProperties.Add(new
                    {
                        name = property.PropertyName,
                        value = property.Value is double number ? DrawingQuery.Round(number) : property.Value,
                        readOnly = property.ReadOnly
                    });
                }
            }

            var scale = reference.ScaleFactors;
            return new
            {
                name = reference.Name,
                effectiveName = DrawingQuery.EffectiveName(reference, transaction),
                isDynamic = reference.IsDynamicBlock,
                position = DrawingQuery.Point(reference.Position),
                rotation = DrawingQuery.Round(reference.Rotation),
                scale = new
                {
                    x = DrawingQuery.Round(scale.X),
                    y = DrawingQuery.Round(scale.Y),
                    z = DrawingQuery.Round(scale.Z)
                },
                attributes,
                dynamicProperties
            };
        }
    }

    public sealed class FindTextCommand : IAutoCadCommand
    {
        public string Method => "autocad.findText";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = FindTextParameters.Parse(parameters);
            var database = context.Database;
            var search = new Search(parsed, DrawingEdit.Top(database));

            foreach (var space in DrawingQuery.ResolveSpaces(database, parsed.Layout))
            {
                var record = (BlockTableRecord)search.Transaction.GetObject(space.BlockId, OpenMode.ForRead);
                search.Walk(record, Matrix3d.Identity, space.Name, new List<string>(), 0, false);
            }

            return new
            {
                total = search.Total,
                truncated = search.Total > search.Items.Count,
                items = search.Items
            };
        }

        private sealed class Search
        {
            private readonly FindTextParameters _parameters;
            private readonly HashSet<ObjectId> _openDefinitions = new HashSet<ObjectId>();

            public Search(FindTextParameters parameters, Transaction transaction)
            {
                _parameters = parameters;
                Transaction = transaction;
            }

            public Transaction Transaction { get; }
            public List<object> Items { get; } = new List<object>();
            public int Total { get; private set; }

            public void Walk(
                BlockTableRecord record,
                Matrix3d transform,
                string layout,
                List<string> insertPath,
                int depth,
                bool inDefinition)
            {
                foreach (var entity in DrawingQuery.Entities(record, Transaction))
                {
                    switch (entity)
                    {
                        case AttributeDefinition _:
                            // Definitions are templates; their references are found through the inserts.
                            break;
                        case DBText text:
                            Consider(text, "text", text.TextString, text.Position, text.Height, transform, layout, insertPath, inDefinition);
                            break;
                        case MText mtext:
                            Consider(mtext, "mtext", mtext.Text, mtext.Location, mtext.TextHeight, transform, layout, insertPath, inDefinition);
                            break;
                        case Dimension dimension:
                            Consider(dimension, "dimension", DrawingQuery.DimensionText(dimension), dimension.TextPosition, null, transform, layout, insertPath, inDefinition);
                            break;
                        case MLeader leader:
                            var leaderText = DrawingQuery.LeaderText(leader);
                            if (leaderText != null)
                            {
                                var position = DrawingQuery.TryExtents(leader)?.MinPoint ?? Point3d.Origin;
                                Consider(leader, "mleader", leaderText, position, null, transform, layout, insertPath, inDefinition);
                            }

                            break;
                        case BlockReference reference:
                            WalkReference(reference, transform, layout, insertPath, depth, inDefinition);
                            break;
                    }
                }
            }

            private void WalkReference(
                BlockReference reference,
                Matrix3d transform,
                string layout,
                List<string> insertPath,
                int depth,
                bool inDefinition)
            {
                var path = new List<string>(insertPath) { DrawingQuery.HandleOf(reference) };
                foreach (var attribute in DrawingQuery.Attributes(reference, Transaction))
                {
                    // Attribute references live in the reference's own coordinate system, like the reference itself.
                    Consider(attribute, "attribute", DrawingQuery.AttributeText(attribute), attribute.Position, attribute.Height, transform, layout, path, inDefinition);
                }

                if (!_parameters.IncludeBlockContents || depth >= FindTextParameters.MaxBlockDepth)
                {
                    return;
                }

                var definitionId = reference.BlockTableRecord;
                if (!_openDefinitions.Add(definitionId))
                {
                    return;
                }

                try
                {
                    var definition = (BlockTableRecord)Transaction.GetObject(definitionId, OpenMode.ForRead);
                    // Xref handles belong to another database and cannot be edited through this drawing.
                    if (!definition.IsFromExternalReference)
                    {
                        Walk(definition, transform * reference.BlockTransform, layout, path, depth + 1, true);
                    }
                }
                finally
                {
                    _openDefinitions.Remove(definitionId);
                }
            }

            private void Consider(
                Entity entity,
                string kind,
                string text,
                Point3d position,
                double? height,
                Matrix3d transform,
                string layout,
                List<string> insertPath,
                bool inDefinition)
            {
                if (text == null || !_parameters.Matcher.IsMatch(text))
                {
                    return;
                }

                Total++;
                if (Items.Count >= _parameters.Limit)
                {
                    return;
                }

                Items.Add(new
                {
                    handle = DrawingQuery.HandleOf(entity),
                    kind,
                    text,
                    layout,
                    position = DrawingQuery.Point(position.TransformBy(transform)),
                    height = height.HasValue ? (double?)DrawingQuery.Round(height.Value) : null,
                    insertPath = insertPath.ToArray(),
                    inBlockDefinition = inDefinition
                });
            }
        }
    }
}
