FeatureScript 2399;
import(path : "onshape/std/common.fs", version : "2399.0");

// Custom bounds for bearing parameters
export const INTERFERENCE_BOUNDS =
{
    (meter)      : [0.0, 0.0001, 0.001],
    (centimeter) : 0.01,
    (millimeter) : 0.1,
    (inch)       : 0.004
} as LengthBoundSpec;

export const FLANGE_DEPTH_BOUNDS =
{
    (meter)      : [0.0, 0.00065, 0.005],
    (centimeter) : 0.065,
    (millimeter) : 0.65,
    (inch)       : 0.026
} as LengthBoundSpec;

export const BEARING_DEPTH_BOUNDS =
{
    (meter)      : [0.0001, 0.0026, 0.02],
    (centimeter) : 0.26,
    (millimeter) : 2.6,
    (inch)       : 0.102
} as LengthBoundSpec;

// Bearing model enumeration
export enum BearingModel
{
    annotation { "Name" : "MF63ZZ (3x6x2.5mm)" }
    MF63ZZ,
    annotation { "Name" : "MF83ZZ (3x8x3mm)" }
    MF83ZZ,
    annotation { "Name" : "MF84ZZ (4x8x3mm)" }
    MF84ZZ,
    annotation { "Name" : "MF85ZZ (5x8x2.5mm)" }
    MF85ZZ,
    annotation { "Name" : "MF95ZZ (5x9x3mm)" }
    MF95ZZ,
    annotation { "Name" : "MF105ZZ (5x10x4mm)" }
    MF105ZZ
}

annotation { "Feature Type Name" : "Flange Bearing Press Fit v2" }
export const flangeBearingPressFitV2 = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Hole edges", "Filter" : EntityType.EDGE && GeometryType.CIRCLE, "MaxNumberOfPicks" : 100 }
        definition.holeEdges is Query;
        
        annotation { "Name" : "Bearing Model" }
        definition.bearingModel is BearingModel;
        
        annotation { "Name" : "Press fit interference (mm)" }
        isLength(definition.interference, INTERFERENCE_BOUNDS);
        
        annotation { "Name" : "Flange recess depth (mm)" }
        isLength(definition.flangeDepth, FLANGE_DEPTH_BOUNDS);
        
        annotation { "Name" : "Bearing depth (mm)" }
        isLength(definition.bearingDepth, BEARING_DEPTH_BOUNDS);
        
        annotation { "Name" : "Through hole", "Default" : false }
        definition.throughHole is boolean;
        
        annotation { "Name" : "Flip direction", "Default" : false }
        definition.flipDirection is boolean;
    }
    {
        // Get bearing dimensions based on model
        const bearingDims = getBearingDimensions(definition.bearingModel);
        
        // Calculate press-fit diameters
        const flangePressFitDia = bearingDims.flangeDia - definition.interference;
        const bearingPressFitDia = bearingDims.bearingOD - definition.interference;
        const boreID = bearingDims.bearingID;
        
        var edgeArray = evaluateQuery(context, definition.holeEdges);
        
        if (size(edgeArray) == 0)
        {
            throw regenError("No holes selected. Please select the circular edges of the holes.");
        }
        
        // Process each circular hole
        for (var i = 0; i < size(edgeArray); i += 1)
        {
            var edge = edgeArray[i];
            
            // Get the circle definition to find center and normal
            var circleDef = evCurveDefinition(context, {
                "edge" : edge
            });
            
            // Get the center point and normal of the circle
            var holeCenter = circleDef.coordSystem.origin;
            var holeNormal = circleDef.coordSystem.zAxis;
            
            // Flip direction if needed
            if (definition.flipDirection)
            {
                holeNormal = -holeNormal;
            }
            
            // Create a sketch plane at the hole
            var sketchPlane = plane(holeCenter, holeNormal);
            
            // Create first sketch for flange recess
            const sketch = newSketchOnPlane(context, id + ("sketch" ~ i), {
                "sketchPlane" : sketchPlane
            });
            
            // Draw flange recess circle (largest diameter)
            skCircle(sketch, "flangeCircle", {
                "center" : vector(0, 0) * millimeter,
                "radius" : flangePressFitDia / 2
            });
            
            skSolve(sketch);
            
            // Get the center point for selecting regions
            var centerPoint = vector(0, 0, 0) * millimeter;
            
            // Try to extrude flange recess - use UP_TO_NEXT if depth might be an issue
            try
            {
                opExtrude(context, id + ("flangeRecess" ~ i), {
                    "entities" : qSketchRegion(id + ("sketch" ~ i)),
                    "direction" : holeNormal,
                    "endBound" : BoundingType.BLIND,
                    "endDepth" : definition.flangeDepth,
                    "operationType" : NewBodyOperationType.REMOVE
                });
            }
            catch
            {
                // If blind depth fails, try UP_TO_NEXT
                opExtrude(context, id + ("flangeRecess" ~ i), {
                    "entities" : qSketchRegion(id + ("sketch" ~ i)),
                    "direction" : holeNormal,
                    "endBound" : BoundingType.UP_TO_NEXT,
                    "operationType" : NewBodyOperationType.REMOVE
                });
            }
            
            // Delete the flange sketch before making the bearing sketch
            opDeleteBodies(context, id + ("deleteFlangeSketch" ~ i), {
                "entities" : qCreatedBy(id + ("sketch" ~ i), EntityType.BODY)
            });
            
            // Create another sketch for the bearing body
            const sketch2 = newSketchOnPlane(context, id + ("sketch2_" ~ i), {
                "sketchPlane" : sketchPlane
            });
            
            skCircle(sketch2, "bearingCircle", {
                "center" : vector(0, 0) * millimeter,
                "radius" : bearingPressFitDia / 2
            });
            
            skSolve(sketch2);
            
            // Extrude bearing body pocket
            try
            {
                opExtrude(context, id + ("bearingPocket" ~ i), {
                    "entities" : qSketchRegion(id + ("sketch2_" ~ i)),
                    "direction" : holeNormal,
                    "endBound" : BoundingType.BLIND,
                    "endDepth" : definition.bearingDepth,
                    "operationType" : NewBodyOperationType.REMOVE
                });
            }
            catch
            {
                opExtrude(context, id + ("bearingPocket" ~ i), {
                    "entities" : qSketchRegion(id + ("sketch2_" ~ i)),
                    "direction" : holeNormal,
                    "endBound" : BoundingType.UP_TO_NEXT,
                    "operationType" : NewBodyOperationType.REMOVE
                });
            }
            
            // Delete the bearing sketch
            opDeleteBodies(context, id + ("deleteBearingSketch" ~ i), {
                "entities" : qCreatedBy(id + ("sketch2_" ~ i), EntityType.BODY)
            });
            
            // Create final sketch for the bore
            const sketch3 = newSketchOnPlane(context, id + ("sketch3_" ~ i), {
                "sketchPlane" : sketchPlane
            });
            
            skCircle(sketch3, "boreCircle", {
                "center" : vector(0, 0) * millimeter,
                "radius" : boreID / 2
            });
            
            skSolve(sketch3);
            
            // Extrude center bore
            if (definition.throughHole)
            {
                opExtrude(context, id + ("boreThroughHole" ~ i), {
                    "entities" : qSketchRegion(id + ("sketch3_" ~ i)),
                    "direction" : holeNormal,
                    "endBound" : BoundingType.THROUGH_ALL,
                    "operationType" : NewBodyOperationType.REMOVE
                });
            }
            else
            {
                try
                {
                    opExtrude(context, id + ("boreBlindHole" ~ i), {
                        "entities" : qSketchRegion(id + ("sketch3_" ~ i)),
                        "direction" : holeNormal,
                        "endBound" : BoundingType.BLIND,
                        "endDepth" : definition.bearingDepth,
                        "operationType" : NewBodyOperationType.REMOVE
                    });
                }
                catch
                {
                    opExtrude(context, id + ("boreBlindHole" ~ i), {
                        "entities" : qSketchRegion(id + ("sketch3_" ~ i)),
                        "direction" : holeNormal,
                        "endBound" : BoundingType.UP_TO_NEXT,
                        "operationType" : NewBodyOperationType.REMOVE
                    });
                }
            }
            
            // Delete the bore sketch
            opDeleteBodies(context, id + ("deleteBoreSketch" ~ i), {
                "entities" : qCreatedBy(id + ("sketch3_" ~ i), EntityType.BODY)
            });
        }
    });

// Function to get bearing dimensions
function getBearingDimensions(model is BearingModel) returns map
{
    if (model == BearingModel.MF63ZZ)
    {
        return {
            "bearingOD" : 6.0 * millimeter,
            "bearingID" : 3.0 * millimeter,
            "bearingHeight" : 2.5 * millimeter,
            "flangeDia" : 7.2 * millimeter,
            "flangeThickness" : 0.6 * millimeter
        };
    }
    else if (model == BearingModel.MF83ZZ)
    {
        return {
            "bearingOD" : 8.0 * millimeter,
            "bearingID" : 3.0 * millimeter,
            "bearingHeight" : 3.0 * millimeter,
            "flangeDia" : 9.5 * millimeter,
            "flangeThickness" : 0.6 * millimeter
        };
    }
    else if (model == BearingModel.MF84ZZ)
    {
        return {
            "bearingOD" : 8.0 * millimeter,
            "bearingID" : 4.0 * millimeter,
            "bearingHeight" : 3.0 * millimeter,
            "flangeDia" : 9.5 * millimeter,
            "flangeThickness" : 0.6 * millimeter
        };
    }
    else if (model == BearingModel.MF85ZZ)
    {
        return {
            "bearingOD" : 8.0 * millimeter,
            "bearingID" : 5.0 * millimeter,
            "bearingHeight" : 2.5 * millimeter,
            "flangeDia" : 9.5 * millimeter,
            "flangeThickness" : 0.6 * millimeter
        };
    }
    else if (model == BearingModel.MF95ZZ)
    {
        return {
            "bearingOD" : 9.0 * millimeter,
            "bearingID" : 5.0 * millimeter,
            "bearingHeight" : 3.0 * millimeter,
            "flangeDia" : 10.5 * millimeter,
            "flangeThickness" : 0.6 * millimeter
        };
    }
    else // MF105ZZ
    {
        return {
            "bearingOD" : 10.0 * millimeter,
            "bearingID" : 5.0 * millimeter,
            "bearingHeight" : 4.0 * millimeter,
            "flangeDia" : 11.5 * millimeter,
            "flangeThickness" : 0.8 * millimeter
        };
    }
}
